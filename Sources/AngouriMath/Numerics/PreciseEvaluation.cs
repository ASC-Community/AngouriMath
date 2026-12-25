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

namespace AngouriMath.Numerics
{
    /// <summary>
    /// An interval of decimals at a working precision the evaluation carries: every operation
    /// rounds its lower bound down and its upper bound up in that many digits, so the exact value
    /// is inside. <see cref="Interval"/>'s second tier, for where doubles cannot tell.
    /// </summary>
    internal readonly struct PreciseInterval
    {
        internal readonly EDecimal Low;
        internal readonly EDecimal High;

        internal PreciseInterval(EDecimal low, EDecimal high)
        {
            Low = low;
            High = high;
        }

        internal static PreciseInterval Exactly(EDecimal value) => new(value, value);

        internal bool IsFinite => Low.IsFinite && High.IsFinite;
        internal bool IsZero => Low.IsZero && High.IsZero;
        internal bool ContainsZero => Low.Sign <= 0 && High.Sign >= 0;
        internal EDecimal Magnitude => EDecimal.Max(Low.Abs(), High.Abs());
        internal EDecimal Mignitude => ContainsZero ? EDecimal.Zero : EDecimal.Min(Low.Abs(), High.Abs());

        internal PreciseInterval Negate() => new(High.Negate(), Low.Negate());
    }

    /// <summary>A rectangle of two <see cref="PreciseInterval"/>s.</summary>
    internal readonly struct PreciseComplexInterval
    {
        internal readonly PreciseInterval Re;
        internal readonly PreciseInterval Im;

        internal PreciseComplexInterval(PreciseInterval re, PreciseInterval im)
        {
            Re = re;
            Im = im;
        }

        internal bool IsFinite => Re.IsFinite && Im.IsFinite;
        internal bool IsReal => Im.IsZero;
    }

    /// <summary>
    /// <see cref="IntervalEvaluation"/> at a requested number of significant digits, for the
    /// points where double intervals are too wide to tell -- the digits lost to cancellation --
    /// or land on a cut by a rounding. The precision is an argument, never a setting.
    /// </summary>
    internal sealed class PreciseEvaluation
    {
        private readonly int digits;
        private readonly EContext down;
        private readonly EContext up;
        private readonly EContext near;
        private readonly EDecimal unit;
        private readonly EDecimal fixedPointError;
        private readonly EDecimal least;
        private readonly PreciseComplexInterval undefined =
            new(new(EDecimal.NaN, EDecimal.NaN), new(EDecimal.NaN, EDecimal.NaN));

        // Values already worked out, by node: an expression substituted at several points shares
        // every subtree free of the point, and each of those is worked out once.
        private readonly Dictionary<Entity, PreciseComplexInterval> known = new(ByReference.Instance);

        // The roots a sum over roots is working through, each under a name of its own and as the
        // rectangle that encloses it.
        private Dictionary<Variable, PreciseComplexInterval>? bound;

        // Set only by OnEachSideOfTheCuts: for each node whose logarithm or power takes an argument
        // enclosed across the negative real axis, the side it is taken on this time and how many there
        // are, and the order those nodes were met in.
        private Dictionary<Entity, (int Side, int Sides)>? sides;
        private List<Entity>? met;

        // One set of contexts per precision, for the life of the process: the library's constant
        // cache and its guard-digit contexts are keyed by the context instance, so contexts
        // built afresh for every evaluation had pi and the logarithm tables recomputed each time.
        [AngouriMath.Core.ConstantField]
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (EContext Down, EContext Up, EContext Near)> contexts = new();

        private PreciseEvaluation(int digits)
        {
            this.digits = digits;
            (down, up, near) = contexts.GetOrAdd(digits, static d => (
                EContext.ForPrecisionAndRounding(d, ERounding.Floor),
                EContext.ForPrecisionAndRounding(d, ERounding.Ceiling),
                EContext.ForPrecisionAndRounding(d + 10, ERounding.HalfEven)));
            unit = EDecimal.FromString("1E-" + (digits - 2));
            fixedPointError = EDecimal.FromString("1E-" + (digits + 5));
            least = EDecimal.FromString("1E-" + (digits + 30));
        }

        /// <summary>
        /// An evaluation in <paramref name="digits"/> digits that remembers what it has worked
        /// out, for evaluating several expressions that share subtrees.
        /// </summary>
        internal static PreciseEvaluation In(int digits) => new(digits);

        /// <summary>The interval <paramref name="expr"/> evaluates to in <paramref name="digits"/> digits, or null.</summary>
        internal static PreciseComplexInterval? Of(Entity expr, int digits) => In(digits).ValueOf(expr);

        /// <summary>
        /// Intervals of which one holds the value of <paramref name="expr"/>, one for each choice of side
        /// at the logarithms and powers whose argument is enclosed across the negative real axis; null
        /// where one of them cannot be worked out, or more than <paramref name="most"/> are needed.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A number that is a negative real is enclosed across the axis when it is reached through
        /// complex intermediates, and the principal logarithm jumps there, so <see cref="Of"/> has no
        /// value for its square root. A root of a quartic written by Ferrari's formula is such a
        /// square root: in <c>sqrt(-3 + 2x) - sqrt(3 + 5x + x^2) = -1</c> its argument is
        /// <c>-10.755</c> with an imaginary part of <c>2e-96</c> either way, and the root,
        /// <c>-0.256 - 1.640i</c>, was undecided over the reals.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </para>
        /// <para>
        /// The argument is above the axis or on it, where the principal argument is <c>pi</c>, or below
        /// it, and the logarithm of each part is enclosed apart. Where the library takes the real root
        /// of a negative real (<see cref="IntervalEvaluation.TheRealRootIsTaken"/>) the argument may
        /// be that real number too, and that root is a third side. Whichever side the exact argument
        /// is on, the interval worked out with that choice at every such node holds the value.
        /// </para>
        /// </remarks>
        internal static List<PreciseComplexInterval>? OnEachSideOfTheCuts(Entity expr, int digits, int most)
        {
            var sides = new Dictionary<Entity, (int Side, int Sides)>(ByReference.Instance);
            var met = new List<Entity>();
            var values = new List<PreciseComplexInterval>();
            while (values.Count < most)
            {
                if (new PreciseEvaluation(digits) { sides = sides, met = met }.ValueOf(expr) is not { } value)
                    return null;
                values.Add(value);
                // The next choice, the last node met taken on its next side. A node's argument is worked
                // out before its side is chosen, from the nodes met before it, so those keep their sides
                // and the nodes after it are met afresh.
                while (met.Count > 0 && sides[met[met.Count - 1]] is var last && last.Side == last.Sides - 1)
                {
                    sides.Remove(met[met.Count - 1]);
                    met.RemoveAt(met.Count - 1);
                }
                if (met.Count == 0)
                    return values;
                var next = sides[met[met.Count - 1]];
                sides[met[met.Count - 1]] = (next.Side + 1, next.Sides);
            }
            return null;
        }

        /// <summary>The side <paramref name="node"/> is taken on, of <paramref name="count"/>, in <see cref="OnEachSideOfTheCuts"/>.</summary>
        private int SideOf(Entity node, int count)
        {
            if (!sides!.TryGetValue(node, out var chosen))
            {
                chosen = (0, count);
                sides[node] = chosen;
                met!.Add(node);
            }
            return chosen.Side;
        }

        /// <summary>Whether <paramref name="a"/> is enclosed across the negative real axis.</summary>
        private static bool AcrossTheCut(PreciseComplexInterval a)
            => !a.IsReal && a.Re.High.Sign < 0 && a.Im.ContainsZero;

        /// <summary>The interval <paramref name="expr"/> evaluates to, or null.</summary>
        internal PreciseComplexInterval? ValueOf(Entity expr)
        {
            var value = Evaluate(expr);
            return value.IsFinite ? value : null;
        }

        private sealed class ByReference : IEqualityComparer<Entity>
        {
            [AngouriMath.Core.ConstantField] internal static readonly ByReference Instance = new();
            public bool Equals(Entity? x, Entity? y) => ReferenceEquals(x, y);
            public int GetHashCode(Entity obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
        }

        /// <summary>The three-way agreement of <see cref="IntervalEvaluation.Agree"/>, in decimals.</summary>
        internal static bool? Agree(PreciseComplexInterval left, PreciseComplexInterval right, double relativeTolerance)
        {
            var context = EContext.ForPrecision(30);
            var reDifference = new PreciseInterval(left.Re.Low.Subtract(right.Re.High, context), left.Re.High.Subtract(right.Re.Low, context));
            var imDifference = new PreciseInterval(left.Im.Low.Subtract(right.Im.High, context), left.Im.High.Subtract(right.Im.Low, context));
            var scale = EDecimal.Max(EDecimal.One, EDecimal.Max(
                EDecimal.Max(left.Re.Magnitude, left.Im.Magnitude), EDecimal.Max(right.Re.Magnitude, right.Im.Magnitude)));
            var allowed = scale.Multiply(EDecimal.FromDouble(relativeTolerance), context);
            var largest = EDecimal.Max(reDifference.Magnitude, imDifference.Magnitude);
            if (largest.CompareTo(allowed) <= 0)
                return true;
            var smallest = EDecimal.Max(reDifference.Mignitude, imDifference.Mignitude);
            if (smallest.CompareTo(allowed) > 0)
                return false;
            return null;
        }

        // ---- real intervals -------------------------------------------------------------

        private PreciseInterval Add(PreciseInterval a, PreciseInterval b)
            => a.IsZero ? b : b.IsZero ? a : new(a.Low.Add(b.Low, down), a.High.Add(b.High, up));

        private PreciseInterval Subtract(PreciseInterval a, PreciseInterval b) => Add(a, b.Negate());

        /// <summary>The product, exactly zero where either factor is, as <see cref="Interval"/>'s is.</summary>
        private PreciseInterval Multiply(PreciseInterval a, PreciseInterval b)
        {
            if (a.IsZero || b.IsZero)
                return PreciseInterval.Exactly(EDecimal.Zero);
            // Where neither straddles zero, the ends are products of ends: two multiplications.
            if (a.Low.Sign >= 0 && b.Low.Sign >= 0)
                return new(a.Low.Multiply(b.Low, down), a.High.Multiply(b.High, up));
            if (a.High.Sign <= 0 && b.High.Sign <= 0)
                return new(a.High.Multiply(b.High, down), a.Low.Multiply(b.Low, up));
            if (a.Low.Sign >= 0 && b.High.Sign <= 0)
                return new(a.High.Multiply(b.Low, down), a.Low.Multiply(b.High, up));
            if (a.High.Sign <= 0 && b.Low.Sign >= 0)
                return new(a.Low.Multiply(b.High, down), a.High.Multiply(b.Low, up));
            var lows = new[] { a.Low.Multiply(b.Low, down), a.Low.Multiply(b.High, down), a.High.Multiply(b.Low, down), a.High.Multiply(b.High, down) };
            var highs = new[] { a.Low.Multiply(b.Low, up), a.Low.Multiply(b.High, up), a.High.Multiply(b.Low, up), a.High.Multiply(b.High, up) };
            return new(Min(lows), Max(highs));
        }

        private PreciseInterval Divide(PreciseInterval a, PreciseInterval b)
        {
            if (!a.IsFinite || !b.IsFinite || b.ContainsZero)
                return new(EDecimal.NaN, EDecimal.NaN);
            if (a.IsZero)
                return PreciseInterval.Exactly(EDecimal.Zero);
            // The divisor is of one sign, so the ends are quotients of ends: two divisions.
            if (b.Low.Sign > 0)
                return a.Low.Sign >= 0 ? new(a.Low.Divide(b.High, down), a.High.Divide(b.Low, up))
                     : a.High.Sign <= 0 ? new(a.Low.Divide(b.Low, down), a.High.Divide(b.High, up))
                     : new(a.Low.Divide(b.Low, down), a.High.Divide(b.Low, up));
            return a.Low.Sign >= 0 ? new(a.High.Divide(b.High, down), a.Low.Divide(b.Low, up))
                 : a.High.Sign <= 0 ? new(a.High.Divide(b.Low, down), a.Low.Divide(b.High, up))
                 : new(a.High.Divide(b.High, down), a.Low.Divide(b.High, up));
        }

        private PreciseInterval Square(PreciseInterval a)
        {
            if (a.ContainsZero)
                return new(EDecimal.Zero, EDecimal.Max(a.Low.Multiply(a.Low, up), a.High.Multiply(a.High, up)));
            var small = a.Mignitude;
            var large = a.Magnitude;
            return new(small.Multiply(small, down), large.Multiply(large, up));
        }

        /// <summary>
        /// A function's value over the interval, from its value at the middle, computed with ten
        /// digits to spare, and a bound on its slope there: the value moves no further than the
        /// slope times the half-width. The function's own error is a unit or two in the last place
        /// of the working precision, relative to the value -- and, for the functions this library
        /// computes in fixed point, <paramref name="absoluteError"/> besides, which is what is
        /// left of it where the value is small.
        /// </summary>
        private PreciseInterval AroundTheMiddle(PreciseInterval a, Func<EDecimal, EDecimal> function, EDecimal slope, EDecimal absoluteError)
        {
            var middle = a.Low.Add(a.High, near).Divide(EDecimal.FromInt32(2), near);
            var halfWidth = EDecimal.Max(a.High.Subtract(middle, up), middle.Subtract(a.Low, up));
            var value = function(middle);
            if (!value.IsFinite)
                return new(EDecimal.NaN, EDecimal.NaN);
            var reach = slope.Multiply(halfWidth, up).Add(value.Abs().Multiply(unit, up), up)
                .Add(EDecimal.Max(absoluteError, least), up);
            return new(value.Subtract(reach, down), value.Add(reach, up));
        }

        /// <summary>
        /// A monotone function's value over the interval: its values at the two ends, computed
        /// with ten digits to spare, each widened by the function's own error -- a unit or two in
        /// the last place of the working precision, relative to the value, and, for a function
        /// computed in fixed point, <paramref name="absoluteError"/> besides.
        /// </summary>
        private PreciseInterval AtTheEnds(PreciseInterval a, Func<EDecimal, EDecimal> function, bool increasing, EDecimal absoluteError)
        {
            var atLow = function(a.Low);
            var atHigh = a.Low.CompareTo(a.High) == 0 ? atLow : function(a.High);
            if (!atLow.IsFinite || !atHigh.IsFinite)
                return new(EDecimal.NaN, EDecimal.NaN);
            var (low, high) = increasing ? (atLow, atHigh) : (atHigh, atLow);
            var floor = EDecimal.Max(absoluteError, least);
            return new(low.Subtract(low.Abs().Multiply(unit, up).Add(floor, up), down),
                       high.Add(high.Abs().Multiply(unit, up).Add(floor, up), up));
        }

        // The exponential and the logarithm are this library's fixed-point series -- a few
        // microseconds, where PeterO's are hundreds -- within a unit of the value, the
        // logarithm's error absolute near one. The square root is PeterO's. The sine, the cosine
        // and the inverse functions are the library's too, in fixed point, and their error is
        // absolute: the sine's grows with the argument, whose reduction by 2 pi uses pi to the
        // same fixed point.

        // Of a number past its reach it is taken as the 0 or the infinity it is near: the 0 is widened by the least
        // error below, which e to that is far below, and with the infinity there is no enclosure.
        // https://github.com/asc-community/AngouriMath/issues/3214
        private PreciseInterval Exp(PreciseInterval a)
            => AtTheEnds(a, x => !x.IsPastTheReachOfAnExponential() ? x.Exponential(near) : x.IsNegative ? EDecimal.Zero : EDecimal.PositiveInfinity,
                increasing: true, EDecimal.Zero);

        private PreciseInterval Log(PreciseInterval a)
            => a.Low.Sign > 0 ? AtTheEnds(a, x => x.NaturalLogarithm(near), increasing: true, fixedPointError) : new(EDecimal.NaN, EDecimal.NaN);

        private PreciseInterval Sqrt(PreciseInterval a)
            => a.Low.Sign >= 0 ? AtTheEnds(a, x => x.Sqrt(near), increasing: true, EDecimal.Zero) : new(EDecimal.NaN, EDecimal.NaN);

        private PreciseInterval Sin(PreciseInterval a) => AroundTheMiddle(a, x => x.Sin(near), EDecimal.One, ReducedArgumentError(a));
        private PreciseInterval Cos(PreciseInterval a) => AroundTheMiddle(a, x => x.Cos(near), EDecimal.One, ReducedArgumentError(a));
        private PreciseInterval Atan(PreciseInterval a) => AtTheEnds(a, x => x.Arctan(near), increasing: true, fixedPointError);

        private EDecimal ReducedArgumentError(PreciseInterval a)
            => fixedPointError.Multiply(EDecimal.Max(EDecimal.One, a.Magnitude), up);

        private PreciseInterval Asin(PreciseInterval a)
            => WithinTheUnitInterval(a) ? AtTheEnds(a, x => x.Arcsin(near), increasing: true, fixedPointError) : new(EDecimal.NaN, EDecimal.NaN);

        private PreciseInterval Acos(PreciseInterval a)
            => WithinTheUnitInterval(a) ? AtTheEnds(a, x => x.Acos(near), increasing: false, fixedPointError) : new(EDecimal.NaN, EDecimal.NaN);

        private static bool WithinTheUnitInterval(PreciseInterval a)
            => a.Low.CompareTo(EDecimal.FromInt32(-1)) >= 0 && a.High.CompareTo(EDecimal.One) <= 0;

        private static EDecimal Min(EDecimal[] values)
        {
            var result = values[0];
            foreach (var value in values)
                if (value.IsNaN() || value.CompareTo(result) < 0) result = value;
            return result;
        }

        private static EDecimal Max(EDecimal[] values)
        {
            var result = values[0];
            foreach (var value in values)
                if (value.IsNaN() || value.CompareTo(result) > 0) result = value;
            return result;
        }

        // ---- complex rectangles ---------------------------------------------------------

        private PreciseComplexInterval Real(PreciseInterval re) => new(re, PreciseInterval.Exactly(EDecimal.Zero));

        private PreciseComplexInterval Add(PreciseComplexInterval a, PreciseComplexInterval b) => new(Add(a.Re, b.Re), Add(a.Im, b.Im));
        private PreciseComplexInterval Subtract(PreciseComplexInterval a, PreciseComplexInterval b) => new(Subtract(a.Re, b.Re), Subtract(a.Im, b.Im));

        private PreciseComplexInterval Multiply(PreciseComplexInterval a, PreciseComplexInterval b)
            => a.IsReal && b.IsReal ? Real(Multiply(a.Re, b.Re))
             : new(Subtract(Multiply(a.Re, b.Re), Multiply(a.Im, b.Im)), Add(Multiply(a.Re, b.Im), Multiply(a.Im, b.Re)));

        private PreciseComplexInterval Divide(PreciseComplexInterval a, PreciseComplexInterval b)
        {
            if (b.IsReal)
                return new(Divide(a.Re, b.Re), a.IsReal ? PreciseInterval.Exactly(EDecimal.Zero) : Divide(a.Im, b.Re));
            var denominator = Add(Square(b.Re), Square(b.Im));
            return new(Divide(Add(Multiply(a.Re, b.Re), Multiply(a.Im, b.Im)), denominator),
                       Divide(Subtract(Multiply(a.Im, b.Re), Multiply(a.Re, b.Im)), denominator));
        }

        private PreciseComplexInterval Exp(PreciseComplexInterval a)
        {
            var modulus = Exp(a.Re);
            return a.IsReal ? Real(modulus) : new(Multiply(modulus, Cos(a.Im)), Multiply(modulus, Sin(a.Im)));
        }

        private PreciseComplexInterval Log(PreciseComplexInterval a)
        {
            if (a.IsReal && a.Re.Low.Sign > 0)
                return Real(Log(a.Re));
            if (a.IsReal && a.Re.High.Sign < 0)
                return new(Log(a.Re.Negate()), Pi());
            if (a.Re.High.Sign <= 0 && a.Im.ContainsZero || a.Re.ContainsZero && a.Im.ContainsZero)
                return undefined;
            var logModulus = Log(Add(Square(a.Re), Square(a.Im)));
            var half = EDecimal.FromString("0.5");
            var re = new PreciseInterval(logModulus.Low.Multiply(half, down), logModulus.High.Multiply(half, up));
            // The argument over a rectangle off the cut takes its extremes at the corners.
            var corners = new[]
            {
                a.Im.Low.Arctan2(a.Re.Low, near), a.Im.Low.Arctan2(a.Re.High, near),
                a.Im.High.Arctan2(a.Re.Low, near), a.Im.High.Arctan2(a.Re.High, near),
            };
            var low = Min(corners);
            var high = Max(corners);
            var slack = EDecimal.Max(low.Abs(), high.Abs()).Multiply(unit, up).Add(fixedPointError, up);
            return new(re, new(low.Subtract(slack, down), high.Add(slack, up)));
        }

        private PreciseComplexInterval Pow(PreciseComplexInterval a, long exponent)
        {
            if (exponent < 0)
                return Divide(Real(PreciseInterval.Exactly(EDecimal.One)), Pow(a, -exponent));
            var result = Real(PreciseInterval.Exactly(EDecimal.One));
            var power = a;
            while (exponent > 0)
            {
                if ((exponent & 1) == 1)
                    result = Multiply(result, power);
                exponent >>= 1;
                if (exponent > 0)
                    power = Multiply(power, power);
            }
            return result;
        }

        private PreciseComplexInterval Pow(PreciseComplexInterval a, PreciseComplexInterval exponent)
        {
            if (a.IsReal && a.Re.Low.Sign >= 0 && exponent.IsReal && exponent.Re.Low.CompareTo(EDecimal.FromString("0.5")) == 0
                && exponent.Re.High.CompareTo(EDecimal.FromString("0.5")) == 0)
                return Real(Sqrt(a.Re));
            if (a.IsReal && a.Re.Low.Sign > 0 && exponent.IsReal)
                return Real(Exp(Multiply(exponent.Re, Log(a.Re))));
            return Exp(Multiply(exponent, Log(a)));
        }

        /// <summary>
        /// The principal logarithm of the part of <paramref name="a"/>, which is across the negative
        /// real axis, above the axis or on it where <paramref name="upper"/>, and below it otherwise.
        /// </summary>
        private PreciseComplexInterval LogOnASide(PreciseComplexInterval a, bool upper)
        {
            var logModulus = Log(Add(Square(a.Re), Square(a.Im)));
            var half = EDecimal.FromString("0.5");
            var re = new PreciseInterval(logModulus.Low.Multiply(half, down), logModulus.High.Multiply(half, up));
            var pi = Pi();
            // With the real part negative, the argument is furthest from +-pi at the corners with the
            // largest imaginary part on that side.
            var im = upper ? a.Im.High : a.Im.Low;
            var corners = new[] { im.Arctan2(a.Re.Low, near), im.Arctan2(a.Re.High, near) };
            var nearest = upper ? Min(corners) : Max(corners);
            var slack = nearest.Abs().Multiply(unit, up).Add(fixedPointError, up);
            return new(re, upper
                ? new PreciseInterval(nearest.Subtract(slack, down), pi.High)
                : new PreciseInterval(pi.High.Negate(), nearest.Add(slack, up)));
        }

        private PreciseComplexInterval Sin(PreciseComplexInterval a)
        {
            if (a.IsReal)
                return Real(Sin(a.Re));
            var (cosh, sinh) = CoshSinh(a.Im);
            return new(Multiply(Sin(a.Re), cosh), Multiply(Cos(a.Re), sinh));
        }

        private PreciseComplexInterval Cos(PreciseComplexInterval a)
        {
            if (a.IsReal)
                return Real(Cos(a.Re));
            var (cosh, sinh) = CoshSinh(a.Im);
            return new(Multiply(Cos(a.Re), cosh), Multiply(Sin(a.Re), sinh).Negate());
        }

        private (PreciseInterval Cosh, PreciseInterval Sinh) CoshSinh(PreciseInterval b)
        {
            var expUp = Exp(b);
            var expDown = Exp(b.Negate());
            var half = PreciseInterval.Exactly(EDecimal.FromString("0.5"));
            return (Multiply(Add(expUp, expDown), half), Multiply(Subtract(expUp, expDown), half));
        }

        private PreciseInterval Pi()
            => Constant(
                "3.14159265358979323846264338327950288419716939937510582097494459230781640628620899862803482534211706798214808651328230664709384460955058223172535940812848111745028410270193852110555964462294895493038196",
                context => AngouriMath.InternalAMExtensions.ConstantCache.Lookup(context).Pi);

        private PreciseInterval HalfPi()
        {
            var pi = Pi();
            var half = EDecimal.FromString("0.5");
            return new(pi.Low.Multiply(half, down), pi.High.Multiply(half, up));
        }

        private PreciseInterval E()
            => Constant(
                "2.71828182845904523536028747135266249775724709369995957496696762772407663035354759457138217852516642742746639193200305992181741359662904357290033429526059563073813232862794349076323382988075319525101901",
                context => AngouriMath.InternalAMExtensions.ConstantCache.Lookup(context).E);

        private PreciseInterval EulerGamma()
            => Constant(
                "0.57721566490153286060651209008240243104215933593992359880576723488486772677766467093694706329174674951463144724980708248096050401448654283622417399764492353625350033374293733773767394279259525824709491",
                Number.EulerGamma);

        /// <summary>
        /// A constant as an interval: the <paramref name="known"/> digits of it rounded each way, where they
        /// are more than the working precision; otherwise <paramref name="compute"/>d to ten digits
        /// past it and widened as a function's value is. The digits held are about two hundred, and
        /// rounding them to more reads them as exact, so each bound was the same number, a unit in
        /// their last place from the constant: the residual of a Cardano root of
        /// <c>x^3 - 2.75 10^60 x - 1.5 10^90</c> in its own cubic, about <c>10^-309</c> in 400 digits,
        /// was enclosed as the point <c>-5.4 10^-112 + 9.0 10^-112 i</c>, and the root, shown not to
        /// be one, was dropped from <c>i x + x^2 - 2 conj(x) = 0</c> with x written as <c>10^-30 x</c>.
        /// </summary>
        private PreciseInterval Constant(string known, Func<EContext, EDecimal> compute)
        {
            var value = EDecimal.FromString(known);
            if (value.UnsignedMantissa.GetDigitCountAsEInteger().CompareTo(digits + 10) > 0)
                return new(value.RoundToPrecision(down), value.RoundToPrecision(up));
            value = compute(near);
            var slack = value.Abs().Multiply(unit, up).Add(least, up);
            return new(value.Subtract(slack, down), value.Add(slack, up));
        }

        private PreciseComplexInterval Evaluate(Entity expr)
        {
            // Ahead of the values remembered by node: a name bound to one root now is bound to
            // another the next time round.
            if (bound is not null && expr is Variable name && bound.TryGetValue(name, out var root))
                return root;
            if (known.TryGetValue(expr, out var value))
                return value;
            if (sharingPowers > 0 && bound is null && sides is null && expr is Powf(_, not Number.Integer))
            {
                var shared = sharedPowers ??= new();
                if (!shared.TryGetValue(digits, out var atTheseDigits))
                    shared[digits] = atTheseDigits = new();
                if (!atTheseDigits.TryGetValue(expr, out value))
                    atTheseDigits[expr] = value = EvaluateNode(expr);
                known[expr] = value;
                return value;
            }
            value = EvaluateNode(expr);
            known[expr] = value;
            return value;
        }

        // Set by SharingPowers: the powers worked out in this scope, by digits and by what they are written as.
        [System.ThreadStatic] private static Dictionary<int, Dictionary<Entity, PreciseComplexInterval>>? sharedPowers;
        [System.ThreadStatic] private static int sharingPowers;

        /// <summary>
        /// A scope in which a power other than a whole one, the costly node, is worked out once for each number
        /// of digits however many evaluations meet it, matched by what it is written as rather than by node.
        /// The three roots of a cubic by Cardano's formula are each written with the same cube root, and each
        /// was enclosed to more than four thousand digits apart, in about half a minute.
        /// https://github.com/asc-community/AngouriMath/issues/2913
        /// A thread-static scope, so what it covers is synchronous.
        /// </summary>
        internal static PowersShared SharingPowers()
        {
            sharingPowers++;
            return default;
        }

        /// <summary>Closes <see cref="SharingPowers"/>.</summary>
        internal readonly struct PowersShared : System.IDisposable
        {
            public void Dispose()
            {
                if (--sharingPowers == 0)
                    sharedPowers = null;
            }
        }

        /// <remarks>
        /// The arithmetic is what nests deep, so it is kept apart from the other arms, whose
        /// temporaries would otherwise widen every frame of the recursion, as in
        /// <see cref="IntervalEvaluation"/>.
        /// </remarks>
        private PreciseComplexInterval EvaluateNode(Entity expr)
        {
            switch (expr)
            {
                case Sumf(var left, var right):
                    return Evaluate(left) is { IsFinite: true } lSumf ? Add(lSumf, Evaluate(right)) : undefined;
                case Minusf(var left, var right):
                    return Evaluate(left) is { IsFinite: true } lMinusf ? Subtract(lMinusf, Evaluate(right)) : undefined;
                case Mulf(var left, var right):
                    return Multiply(Evaluate(left), Evaluate(right));
                case Divf(var left, var right):
                    return Evaluate(left) is { IsFinite: true } lDivf ? Divide(lDivf, Evaluate(right)) : undefined;
                case Powf(var @base, Number.Integer power) when power.EInteger.CanFitInInt32():
                    return Pow(Evaluate(@base), power.EInteger.ToInt32Checked());
                default:
                    return EvaluateOtherThanArithmetic(expr);
            }
        }

        /// <summary>An interval holding <paramref name="part"/>, at the digits being worked to.</summary>
        private PreciseInterval Part(Number.Real part)
            => part is Number.Rational rational
                ? new(rational.ERational.ToEDecimal(down), rational.ERational.ToEDecimal(up))
                : new(part.EDecimal.RoundToPrecision(down), part.EDecimal.RoundToPrecision(up));

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private PreciseComplexInterval EvaluateOtherThanArithmetic(Entity expr)
        {
            switch (expr)
            {
                case Number.Rational rational:
                {
                    var value = rational.ERational;
                    return Real(new(value.ToEDecimal(down), value.ToEDecimal(up)));
                }
                // Each part enclosed as the number it is: a rational part from its exact value, as a
                // rational is above, and not from its decimal, which is rounded to the working digits
                // and so enclosed only to them. Past them the interval left the value out: the root of
                // cos(2x) - sin(x) - 1 = 0 with 23/108 + 1/24 i in it left the residual
                // -3.7e-102 - 1.7e-102 i at 111 digits, an enclosure without 0 in it, and the equation
                // times 10^7 was declined as solved by a root that is not one.
                case Number.Complex number:
                    return new(Part(number.RealPart), Part(number.ImaginaryPart));
                case Variable variable when variable == MathS.pi:
                    return Real(Pi());
                case Variable variable when variable == MathS.e:
                    return Real(E());
                case Variable variable when variable == MathS.eulergamma:
                    return Real(EulerGamma());
                case Powf(var @base, var exponent):
                {
                    if (@base == MathS.e)
                    {
                        var power = Evaluate(exponent);
                        // e ^ (a + k pi i) is real: (-1)^k e^a, which an interval for k pi does not show.
                        // https://github.com/asc-community/AngouriMath/issues/2961
                        if (!power.IsReal && IntervalEvaluation.WholeTurnsOfPi(exponent) is { } turns)
                            return turns.IsEven ? Real(Exp(power.Re)) : Negate(Real(Exp(power.Re)));
                        return Exp(power);
                    }
                    var evaluatedBase = Evaluate(@base);
                    var realRoot = IntervalEvaluation.TheRealRootIsTaken(exponent);
                    // The real root where the library's power takes it, as in the doubles.
                    // https://github.com/asc-community/AngouriMath/issues/2089
                    if (realRoot is { } numerator && evaluatedBase.IsReal && evaluatedBase.Re.High.Sign < 0)
                    {
                        var modulus = Pow(Real(evaluatedBase.Re.Negate()), Evaluate(exponent));
                        return numerator.IsEven ? modulus : Negate(modulus);
                    }
                    if (sides is not null && AcrossTheCut(evaluatedBase))
                        switch (SideOf(expr, realRoot is null ? 2 : 3))
                        {
                            case 2:
                                var modulus = Pow(Real(evaluatedBase.Re.Negate()), Evaluate(exponent));
                                return realRoot!.IsEven ? modulus : Negate(modulus);
                            case var side:
                                return Exp(Multiply(Evaluate(exponent), LogOnASide(evaluatedBase, upper: side == 0)));
                        }
                    return Pow(evaluatedBase, Evaluate(exponent));
                }
                case Sinf(var argument):
                    return Sin(Evaluate(argument));
                case Cosf(var argument):
                    return Cos(Evaluate(argument));
                case Tanf(var argument):
                {
                    var inner = Evaluate(argument);
                    return Divide(Sin(inner), Cos(inner));
                }
                case Cotanf(var argument):
                {
                    var inner = Evaluate(argument);
                    return Divide(Cos(inner), Sin(inner));
                }
                case Secantf(var argument):
                    return Divide(Real(PreciseInterval.Exactly(EDecimal.One)), Cos(Evaluate(argument)));
                case Cosecantf(var argument):
                    return Divide(Real(PreciseInterval.Exactly(EDecimal.One)), Sin(Evaluate(argument)));
                case Logf(var @base, var antilogarithm):
                {
                    var evaluatedAntilogarithm = Evaluate(antilogarithm);
                    var logarithm = sides is not null && AcrossTheCut(evaluatedAntilogarithm)
                        ? LogOnASide(evaluatedAntilogarithm, upper: SideOf(expr, 2) == 0)
                        : Log(evaluatedAntilogarithm);
                    return @base == MathS.e ? logarithm : Divide(logarithm, Log(Evaluate(@base)));
                }
                case Arctanf(var argument):
                    return RealOnly(Evaluate(argument), Atan);
                case Arcsinf(var argument):
                    return Arcsin(Evaluate(argument));
                case Arccosf(var argument):
                    return Arccos(Evaluate(argument));
                case Arccotanf(var argument):
                    return RealOnly(Evaluate(argument), x => x.IsZero ? HalfPi() : Atan(Divide(PreciseInterval.Exactly(EDecimal.One), x)));
                case Arcsecantf(var argument):
                    return Arccos(Divide(Real(PreciseInterval.Exactly(EDecimal.One)), Evaluate(argument)));
                case Arccosecantf(var argument):
                    return Arcsin(Divide(Real(PreciseInterval.Exactly(EDecimal.One)), Evaluate(argument)));
                // The parts, which the conditions a derivative through a branch cut carries ask:
                // https://github.com/asc-community/AngouriMath/issues/2819
                case Ref(var argument):
                {
                    var inner = Evaluate(argument);
                    return inner.IsFinite ? Real(inner.Re) : undefined;
                }
                case Imf(var argument):
                {
                    var inner = Evaluate(argument);
                    return inner.IsFinite ? Real(inner.Im) : undefined;
                }
                case Absf(var argument):
                {
                    var inner = Evaluate(argument);
                    if (!inner.IsReal)
                        return Real(Sqrt(Add(Square(inner.Re), Square(inner.Im))));
                    var re = inner.Re;
                    return Real(re.ContainsZero ? new(EDecimal.Zero, re.Magnitude) : re.Low.Sign > 0 ? re : re.Negate());
                }
                case Signumf(var argument):
                {
                    var inner = Evaluate(argument);
                    if (!inner.IsFinite || !inner.IsReal || inner.Re.ContainsZero)
                        return undefined;
                    return Real(PreciseInterval.Exactly(inner.Re.Low.Sign > 0 ? EDecimal.One : EDecimal.One.Negate()));
                }
                case Providedf(var inner, var predicate):
                    return Decide(predicate) == true ? Evaluate(inner) : undefined;
                case Piecewise piecewise:
                    foreach (var @case in piecewise.Cases)
                        switch (Decide(@case.Predicate))
                        {
                            case true:
                                return Evaluate(@case.Expression);
                            case null:
                                return undefined;
                        }
                    return undefined;
                // The Iverson bracket, 1 where its statement holds and 0 where it does not, and
                // undefined where the statement is not decided over the rectangle, as a piecewise is.
                case Iversonf(var statement):
                    return Decide(statement) switch
                    {
                        true => Real(PreciseInterval.Exactly(EDecimal.One)),
                        false => Real(PreciseInterval.Exactly(EDecimal.Zero)),
                        null => undefined,
                    };
                // The special functions, each through its derivative, which is elementary; Ei, Ci
                // and Chi jump across the real line left of 0, and li left of 1.
                case Erff(var argument):
                    return BySlope(Evaluate(argument), Number.Erf, z => Gaussian(z, negative: true), cutEnd: null, remembered: true);
                case Erfcf(var argument):
                    return BySlope(Evaluate(argument), Number.Erfc, z => Gaussian(z, negative: true), cutEnd: null, relativeRightOfZero: true, remembered: true);
                case Erfif(var argument):
                    return BySlope(Evaluate(argument), Number.Erfi, z => Gaussian(z, negative: false), cutEnd: null);
                case Eif(var argument):
                    return BySlope(Evaluate(argument), Number.Ei, z => Divide(Exp(z), z), cutEnd: EDecimal.Zero);
                case Lif(var argument):
                    return BySlope(Evaluate(argument), Number.Li, z => Divide(Real(PreciseInterval.Exactly(EDecimal.One)), Log(z)), cutEnd: EDecimal.One);
                case Sif(var argument):
                    return BySlope(Evaluate(argument), Number.Si, z => Divide(Sin(z), z), cutEnd: null);
                case Cif(var argument):
                    return BySlope(Evaluate(argument), Number.Ci, z => Divide(Cos(z), z), cutEnd: EDecimal.Zero);
                case Shif(var argument):
                    return BySlope(Evaluate(argument), Number.Shi, z => Divide(Half(Subtract(Exp(z), Exp(Negate(z)))), z), cutEnd: null);
                case Chif(var argument):
                    return BySlope(Evaluate(argument), Number.Chi, z => Divide(Half(Add(Exp(z), Exp(Negate(z)))), z), cutEnd: EDecimal.Zero);
                // The upper incomplete gamma function of a constant order, through its derivative in z,
                // -z^(a - 1) e^(-z), jumping across the negative real axis but at a whole order a >= 1. The
                // power's branch is the one this evaluation's powers take. Any other order known only to its
                // last place is taken at both ends, and the value is the hull of the two: across an interval
                // that narrow the function is linear in its order.
                // https://github.com/asc-community/AngouriMath/issues/2075
                case IncompleteGammaf(var parameter, var lowerLimit):
                {
                    var order = Evaluate(parameter);
                    if (!order.IsFinite)
                        return undefined;
                    var z = Evaluate(lowerLimit);
                    // An exact order of odd denominator below 10 is handed to the function as it is written, which then takes
                    // the power's real root on the negative axis, as the powers here do: as a decimal it was the principal
                    // branch there, and gamma(1/3, -2), which is 10.21, came out complex.
                    // https://github.com/asc-community/AngouriMath/issues/2089
                    if (IntervalEvaluation.TheRealRootIsTaken(parameter) is not null && parameter is Number.Rational exactOrder)
                    {
                        var exactLessOne = Subtract(order, Real(PreciseInterval.Exactly(EDecimal.One)));
                        return BySlope(z, w => Number.IncompleteGamma(exactOrder, w), w => Negate(Multiply(Pow(w, exactLessOne), Exp(Negate(w)))), cutEnd: EDecimal.Zero);
                    }
                    var entire = order.IsReal && order.Re.Low.CompareTo(order.Re.High) == 0 && order.Re.Low.IsInteger() && order.Re.Low.Sign > 0;
                    PreciseComplexInterval AtTheOrder(EDecimal re, EDecimal im)
                    {
                        var a = Number.Complex.Create(re, im);
                        var aLessOne = new PreciseComplexInterval(PreciseInterval.Exactly(re.Subtract(EDecimal.One)), PreciseInterval.Exactly(im));
                        return BySlope(z, w => Number.IncompleteGamma(a, w), w => Negate(Multiply(Pow(w, aLessOne), Exp(Negate(w)))), cutEnd: entire ? null : EDecimal.Zero);
                    }
                    var low = AtTheOrder(order.Re.Low, order.Im.Low);
                    if (order.Re.Low.CompareTo(order.Re.High) == 0 && order.Im.Low.CompareTo(order.Im.High) == 0 || !low.IsFinite)
                        return low;
                    var high = AtTheOrder(order.Re.High, order.Im.High);
                    if (!high.IsFinite)
                        return undefined;
                    return new(new(EDecimal.Min(low.Re.Low, high.Re.Low), EDecimal.Max(low.Re.High, high.Re.High)),
                        new(EDecimal.Min(low.Im.Low, high.Im.Low), EDecimal.Max(low.Im.High, high.Im.High)));
                }
                // A sum over the roots of a polynomial, the form Rothstein–Trager answers in: each
                // root enclosed, the summand worked out on its rectangle, and the terms added.
                // https://github.com/asc-community/AngouriMath/issues/1285
                case SumOverSetf(var summand, Variable name, Set.ConditionalSet { Var: Variable w, Predicate: Equalsf(var left, var right) }):
                    return OverTheRoots(summand, name, left - right, w);
                // And a product over them the same way, the factors multiplied.
                // https://github.com/asc-community/AngouriMath/issues/2449
                case ProductOverSetf(var factor, Variable name, Set.ConditionalSet { Var: Variable w, Predicate: Equalsf(var left, var right) }):
                    return OverTheRoots(factor, name, left - right, w, product: true);
                default:
                    return undefined;
            }
        }

        /// <summary>
        /// <paramref name="summand"/> added up over the roots of <paramref name="polynomial"/> in
        /// <paramref name="w"/>, taken by <paramref name="name"/> in turn, or with
        /// <paramref name="product"/> multiplied; undefined where a root cannot be enclosed apart
        /// from the others.
        /// </summary>
        private PreciseComplexInterval OverTheRoots(Entity summand, Variable name, Entity polynomial, Variable w, bool product = false)
        {
            if (RootsEnclosed(polynomial, w) is not { } roots)
                return undefined;
            var total = Real(PreciseInterval.Exactly(product ? EDecimal.One : EDecimal.Zero));
            foreach (var root in roots)
            {
                bound ??= new();
                var own = Variable.CreateTemp(summand.Vars.Concat(bound.Keys).Append(name));
                bound[own] = root;
                var term = Evaluate(summand.Substitute(name, own));
                total = product ? Multiply(total, term) : Add(total, term);
            }
            return total;
        }

        /// <summary>
        /// A rectangle about each root of <paramref name="polynomial"/> in <paramref name="w"/>,
        /// holding that root and no other; null where the polynomial does not have rational
        /// coefficients, or the rectangles cannot be kept apart.
        /// </summary>
        /// <remarks>
        /// Durand–Kerner's approximations <c>z_k</c> at this precision, each enclosed by its
        /// Weierstrass correction <c>w_k = p(z_k)/(a prod_{j != k} (z_k - z_j))</c>, worked out in
        /// intervals. Every root lies in a disk about some <c>z_k - w_k</c> of radius
        /// <c>(n - 1)|w_k|</c>, and a disk apart from the others holds exactly one (Braess and
        /// Hadeler). That disk is inside the one of radius <c>n|w_k|</c> about <c>z_k</c>, whose
        /// square is the rectangle, so rectangles apart from each other hold one root each.
        /// </remarks>
        private List<PreciseComplexInterval>? RootsEnclosed(Entity polynomial, Variable w)
        {
            if (AngouriMath.Functions.SumOverSet.SquareFreeParts(polynomial, w) is not { } parts)
                return null;
            var enclosed = new List<PreciseComplexInterval>();
            foreach (var part in parts)
            {
                var p = part.Factor;
                var n = p.Degree;
                if (n < 1)
                    continue;
                if (AngouriMath.Functions.Algebra.NumericalSolving.DurandKerner.Roots(p, near) is not { } approximations
                    || approximations.Count != n)
                    return null;
                var points = new PreciseComplexInterval[n];
                for (var k = 0; k < n; k++)
                    points[k] = new(PreciseInterval.Exactly(approximations[k].RealPart.EDecimal),
                        PreciseInterval.Exactly(approximations[k].ImaginaryPart.EDecimal));
                var lead = Real(PreciseInterval.Exactly(EDecimal.FromEInteger(p[n])));
                var rectangles = new PreciseComplexInterval[n];
                for (var k = 0; k < n; k++)
                {
                    var value = lead;
                    for (var i = n - 1; i >= 0; i--)
                        value = Add(Multiply(value, points[k]), Real(PreciseInterval.Exactly(EDecimal.FromEInteger(p[i]))));
                    var product = lead;
                    for (var j = 0; j < n; j++)
                        if (j != k)
                            product = Multiply(product, Subtract(points[k], points[j]));
                    var correction = Divide(value, product);
                    if (!correction.IsFinite)
                        return null;
                    var radius = EDecimal.FromInt32(n).Multiply(correction.Re.Magnitude.Add(correction.Im.Magnitude, up), up);
                    var re = points[k].Re.Low;
                    var im = points[k].Im.Low;
                    rectangles[k] = new(new(re.Subtract(radius, down), re.Add(radius, up)), new(im.Subtract(radius, down), im.Add(radius, up)));
                }
                for (var j = 0; j < n; j++)
                    for (var k = j + 1; k < n; k++)
                        if (Overlap(rectangles[j], rectangles[k]))
                            return null;
                enclosed.AddRange(rectangles);
            }
            return enclosed;
        }

        private static bool Overlap(PreciseComplexInterval a, PreciseComplexInterval b)
            => a.Re.Low.CompareTo(b.Re.High) <= 0 && b.Re.Low.CompareTo(a.Re.High) <= 0
            && a.Im.Low.CompareTo(b.Im.High) <= 0 && b.Im.Low.CompareTo(a.Im.High) <= 0;

        /// <summary>
        /// <paramref name="function"/> at a point, in this evaluation's digits, remembered by function and point: a root with
        /// <c>erfc(40)</c> in it, near <c>10^(-696)</c>, is enclosed in eight hundred digits and more each time it is asked
        /// of, and the function was summed afresh each time, a second or more each. A value worked out to more digits
        /// serves fewer, rounded. Cleared, rather than evicted, when full.
        /// </summary>
        private Number.Complex AtAPoint(Func<Number.Complex, Number.Complex> function, EDecimal re, EDecimal im)
        {
            var known = valuesAtPoints ??= new();
            var key = (function.Method, re, im);
            // One worked out to more digits serves, rounded: the digits rise by doubling, and fall back.
            if (known.TryGetValue(key, out var found) && found.Digits >= digits)
                return Number.Complex.Create(found.Value.RealPart.EDecimal.RoundToPrecision(near), found.Value.ImaginaryPart.EDecimal.RoundToPrecision(near));
            var value = function(Number.Complex.Create(re, im));
            if (known.Count >= MostValuesAtPoints)
                known.Clear();
            known[key] = (value, digits);
            return value;
        }

        [ThreadStatic] private static Dictionary<(System.Reflection.MethodInfo Function, EDecimal Re, EDecimal Im), (Number.Complex Value, int Digits)>? valuesAtPoints;

        /// <summary>The most values <see cref="valuesAtPoints"/> holds.</summary>
        private const int MostValuesAtPoints = 64;

        /// <summary>
        /// A special function over the rectangle: its value at the middle, which the library
        /// works out with ten digits to spare, widened by the most the function can move within
        /// the rectangle, and by a unit in the last place of the working precision for its own
        /// error. The most it can move is a bound on the slope times the farthest the rectangle
        /// reaches from the middle, since along the segment from the middle to any point the
        /// function changes by the integral of its derivative there. The bound is the
        /// <paramref name="derivative"/>'s magnitude in intervals over the whole rectangle, and
        /// where that has no value -- a singularity inside -- neither has the function. Off the
        /// real line, a rectangle over the cut along the real line up to
        /// <paramref name="cutEnd"/> is undefined as well: the function jumps there, and the
        /// segment crosses the jump. On the real line itself there is no jump to cross, and the
        /// value is the one the function takes on the cut.
        /// </summary>
        /// <remarks>
        /// With <paramref name="relativeRightOfZero"/>, the library works the function out to its working digits relatively,
        /// not to a fixed number of decimal places, on the real line right of 0, as <c>erfc</c> is, so no error is
        /// added there but the slope's and the last place's: <c>erfc(28)</c> is near <c>6.6 10^(-343)</c>, and its enclosure to a hundred digits held 0, as wide as the <c>10^(-105)</c> added for a function computed to fixed places.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </remarks>
        private PreciseComplexInterval BySlope(PreciseComplexInterval a, Func<Number.Complex, Number.Complex> function,
            Func<PreciseComplexInterval, PreciseComplexInterval> derivative, EDecimal? cutEnd, bool relativeRightOfZero = false, bool remembered = false)
        {
            if (!a.IsFinite)
                return undefined;
            if (cutEnd is { } end && !a.IsReal && a.Im.ContainsZero && a.Re.Low.CompareTo(end) <= 0)
                return undefined;
            var two = EDecimal.FromInt32(2);
            var middleRe = a.Re.Low.Add(a.Re.High, near).Divide(two, near);
            var middleIm = a.Im.Low.Add(a.Im.High, near).Divide(two, near);
            var halfRe = EDecimal.Max(a.Re.High.Subtract(middleRe, up), middleRe.Subtract(a.Re.Low, up));
            var halfIm = EDecimal.Max(a.Im.High.Subtract(middleIm, up), middleIm.Subtract(a.Im.Low, up));
            var reach = halfRe.Multiply(halfRe, up).Add(halfIm.Multiply(halfIm, up), up).Sqrt(up);
            var moved = EDecimal.Zero;
            // A point needs no slope, and Si's derivative at 0 has none written.
            if (!reach.IsZero)
            {
                var slope = derivative(a);
                if (!slope.IsFinite)
                    return undefined;
                var steepest = slope.Re.Magnitude.Multiply(slope.Re.Magnitude, up)
                    .Add(slope.Im.Magnitude.Multiply(slope.Im.Magnitude, up), up).Sqrt(up);
                moved = steepest.Multiply(reach, up);
            }
            // The library's functions read the working precision from the settings; they are
            // given this evaluation's, and no downcasting, which would round the value.
            Number.Complex value;
            using (MathS.Settings.DecimalPrecisionContext.Set(near))
            using (MathS.Settings.DowncastingEnabled.Set(false))
                value = remembered && reach.IsZero ? AtAPoint(function, middleRe, middleIm) : function(Number.Complex.Create(middleRe, middleIm));
            var (re, im) = (value.RealPart.EDecimal, value.ImaginaryPart.EDecimal);
            if (!re.IsFinite || !im.IsFinite)
                return undefined;
            // A value of 0 is one too small for the function, and not known relatively: erfc(10^5000) is not 0.
            var floor = relativeRightOfZero && a.IsReal && a.Re.Low.Sign > 0 && !re.IsZero ? moved : moved.Add(EDecimal.Max(fixedPointError, least), up);
            var reReach = floor.Add(re.Abs().Multiply(unit, up), up);
            var imReach = floor.Add(im.Abs().Multiply(unit, up), up);
            // On the real line an imaginary part that is exactly zero at the middle is zero over
            // the interval, which has no singularity in it: the function is real along the line
            // there, or it would have jumped.
            var imaginary = a.IsReal && im.IsZero ? PreciseInterval.Exactly(EDecimal.Zero) : new(im.Subtract(imReach, down), im.Add(imReach, up));
            return new(new(re.Subtract(reReach, down), re.Add(reReach, up)), imaginary);
        }

        /// <summary>The error functions' derivative, <c>2/sqrt(pi) e^(-z^2)</c>, or <c>e^(z^2)</c> for <c>erfi</c>.</summary>
        private PreciseComplexInterval Gaussian(PreciseComplexInterval z, bool negative)
        {
            var square = Multiply(z, z);
            var twoOverRootPi = Divide(PreciseInterval.Exactly(EDecimal.FromInt32(2)), Sqrt(Pi()));
            return Multiply(Real(twoOverRootPi), Exp(negative ? Negate(square) : square));
        }

        private PreciseComplexInterval Negate(PreciseComplexInterval a) => new(a.Re.Negate(), a.Im.Negate());

        private PreciseComplexInterval Half(PreciseComplexInterval a)
        {
            var half = PreciseInterval.Exactly(EDecimal.FromString("0.5"));
            return new(Multiply(a.Re, half), Multiply(a.Im, half));
        }

        private PreciseComplexInterval RealOnly(PreciseComplexInterval argument, Func<PreciseInterval, PreciseInterval> function)
            => argument.IsReal && argument.Re.IsFinite ? Real(function(argument.Re)) : undefined;

        /// <summary>
        /// The arcsine as the library takes it. Of a real argument outside [-1, 1] it is <c>pi/2 - i arcosh(a)</c> for
        /// <c>a &gt; 1</c> and <c>-pi/2 + i arcosh(-a)</c> for <c>a &lt; -1</c>: arcsin(2) is <c>pi/2 - 1.317i</c>. An
        /// argument enclosed across 1 or -1 has none. Of one off the real line it is the principal
        /// <c>-i ln(i z + sqrt(1 - z^2))</c>, whose logarithm and square root are off their cuts there: arcsin(2 + i) is
        /// <c>1.0634 + 1.4694i</c>.
        /// </summary>
        /// <remarks>
        /// Over the reals a root through such a value was kept as undecided: <c>cos(arcsin(x)) = 137/100</c> was answered
        /// <c>sin(arccos(137/100))</c> and <c>sin(-arccos(137/100))</c>, which are <c>+-0.94i</c>, and
        /// <c>cos(arcsin(x)) = 37/100 i</c> with <c>+-sin(arccos(37/100 i))</c>, about <c>+-1.066</c>, where arcsin is not real.
        /// https://github.com/asc-community/AngouriMath/issues/3010
        /// </remarks>
        private PreciseComplexInterval Arcsin(PreciseComplexInterval argument)
        {
            if (!argument.IsFinite)
                return undefined;
            if (!argument.IsReal)
            {
                var one = Real(PreciseInterval.Exactly(EDecimal.One));
                var root = Exp(Half(Log(Subtract(one, Multiply(argument, argument)))));
                var logarithm = Log(Add(new PreciseComplexInterval(argument.Im.Negate(), argument.Re), root));
                // -i (a + i b) is b - i a.
                return logarithm.IsFinite ? new(logarithm.Im, logarithm.Re.Negate()) : undefined;
            }
            var a = argument.Re;
            if (WithinTheUnitInterval(a))
                return Real(Asin(a));
            if (a.Low.CompareTo(EDecimal.One) > 0)
                return new(HalfPi(), Arcosh(a).Negate());
            if (a.High.CompareTo(EDecimal.FromInt32(-1)) < 0)
                return new(HalfPi().Negate(), Arcosh(a.Negate()));
            return undefined;
        }

        /// <summary>
        /// The arccosine as the library takes it. Of a real argument, off the real line where it is outside [-1, 1]:
        /// <c>arccos(a) = i arcosh(a)</c> for <c>a &gt; 1</c> and <c>pi - i arcosh(-a)</c> for <c>a &lt; -1</c>;
        /// arccos(2) is <c>1.317i</c>. Off the real line <c>pi/2 - arcsin(z)</c>. See <see cref="Arcsin(PreciseComplexInterval)"/>.
        /// </summary>
        private PreciseComplexInterval Arccos(PreciseComplexInterval argument)
        {
            if (!argument.IsFinite)
                return undefined;
            // pi/2 - arcsin(z), off the real line.
            if (!argument.IsReal)
                return Arcsin(argument) is { IsFinite: true } arcsine ? Subtract(Real(HalfPi()), arcsine) : undefined;
            var a = argument.Re;
            if (WithinTheUnitInterval(a))
                return Real(Acos(a));
            if (a.Low.CompareTo(EDecimal.One) > 0)
                return new(PreciseInterval.Exactly(EDecimal.Zero), Arcosh(a));
            if (a.High.CompareTo(EDecimal.FromInt32(-1)) < 0)
                return new(Pi(), Arcosh(a.Negate()).Negate());
            return undefined;
        }

        /// <summary><c>arcosh(a) = ln(a + sqrt(a^2 - 1))</c>, increasing, for <paramref name="a"/> above 1.</summary>
        private PreciseInterval Arcosh(PreciseInterval a)
            => Log(Add(a, Sqrt(Subtract(Square(a), PreciseInterval.Exactly(EDecimal.One)))));

        private bool? Decide(Entity predicate)
        {
            switch (predicate)
            {
                case Entity.Boolean value:
                    return value == Entity.Boolean.True;
                case Notf(var argument):
                    return !Decide(argument);
                case Andf(var left, var right):
                {
                    var l = Decide(left);
                    if (l == false) return false;
                    var r = Decide(right);
                    if (r == false) return false;
                    return l == true && r == true ? true : null;
                }
                case Orf(var left, var right):
                {
                    var l = Decide(left);
                    if (l == true) return true;
                    var r = Decide(right);
                    if (r == true) return true;
                    return l == false && r == false ? false : null;
                }
                case Xorf(var left, var right):
                    return Decide(left) is { } first && Decide(right) is { } second ? first != second : null;
                case Impliesf(var assumption, var conclusion):
                {
                    var a = Decide(assumption);
                    if (a == false) return true;
                    var c = Decide(conclusion);
                    if (c == true) return true;
                    return a == true && c == false ? false : null;
                }
                case Equalsf(var left, var right):
                {
                    var difference = Subtract(Evaluate(left), Evaluate(right));
                    if (!difference.IsFinite)
                        return null;
                    if (difference.Re.Mignitude.Sign > 0 || difference.Im.Mignitude.Sign > 0)
                        return false;
                    return difference.Re.IsZero && difference.Im.IsZero ? true : null;
                }
                case Set.Inf(var element, Set.SpecialSet.Reals):
                {
                    var value = Evaluate(element);
                    if (!value.IsFinite)
                        return null;
                    return value.IsReal ? true : value.Im.Mignitude.Sign > 0 ? false : null;
                }
                case Set.Inf(var element, Set.SpecialSet.Complexes):
                    return Evaluate(element).IsFinite ? true : null;
                case Greaterf(var left, var right):
                    return Compare(left, right) is { } greater ? greater > 0 : null;
                case GreaterOrEqualf(var left, var right):
                    return Compare(left, right, orEqual: true) is { } atLeast ? atLeast >= 0 : null;
                case Lessf(var left, var right):
                    return Compare(right, left) is { } less ? less > 0 : null;
                case LessOrEqualf(var left, var right):
                    return Compare(right, left, orEqual: true) is { } atMost ? atMost >= 0 : null;
                default:
                    return null;
            }
        }

        private int? Compare(Entity left, Entity right, bool orEqual = false)
        {
            var l = Evaluate(left);
            var r = Evaluate(right);
            if (!l.IsFinite || !r.IsFinite || !l.IsReal || !r.IsReal)
                return null;
            if (l.Re.Low.CompareTo(r.Re.High) > 0)
                return 1;
            if (l.Re.High.CompareTo(r.Re.Low) < 0)
                return -1;
            if (orEqual && l.Re.Low.CompareTo(l.Re.High) == 0 && r.Re.Low.CompareTo(r.Re.High) == 0 && l.Re.Low.CompareTo(r.Re.Low) == 0)
                return 0;
            return null;
        }
    }
}
