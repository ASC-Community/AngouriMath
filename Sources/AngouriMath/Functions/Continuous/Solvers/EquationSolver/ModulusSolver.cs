//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using PeterO.Numbers;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Functions.Algebra.AnalyticalSolving
{
    /// <summary>
    /// Equations in moduli: where one is real for every complex <c>x</c>, how one in moduli of
    /// polynomials is solved over the reals, and how one in and out of moduli, conjugates, real
    /// and imaginary parts is solved over the complex numbers.
    /// </summary>
    /// <remarks>
    /// Over the complex numbers <c>|x - 2| = |x - 3|</c> holds on the whole line
    /// <c>Re x = 5/2</c>: both sides are real whatever <c>x</c> is, so the equation is one real
    /// condition on the two real unknowns <c>x</c> is made of, and what solves it is a curve. A
    /// numerical search finds points of it and would answer them as the set. Over the reals the
    /// same equation is <c>x = 5/2</c>, found by cases: between two neighbouring kinks every
    /// modulus has one sign, and the equation there has no moduli.
    /// https://github.com/asc-community/AngouriMath/issues/1573
    /// </remarks>
    internal static class ModulusSolver
    {
        /// <summary>
        /// Whether <paramref name="expr"/> is real for every complex <paramref name="x"/>, read off
        /// its structure: <paramref name="x"/> only ever inside a modulus, and around the moduli
        /// arithmetic with real numbers. A numerical probe could not tell this from a function
        /// that is real at the points it tried.
        /// </summary>
        internal static bool IsRealForEveryComplex(Entity expr, Variable x)
            => expr.ContainsNode(x) && RealWhereverItIs(expr, x);

        /// <summary>
        /// Whether <paramref name="x"/> is both inside a function that is not holomorphic -- a
        /// modulus, a signum, a conjugate, a real or imaginary part, an argument -- and outside every
        /// such function somewhere in <paramref name="expr"/>.
        /// </summary>
        /// <remarks>
        /// Newton's method assumes a holomorphic function, and over the complex numbers
        /// <c>|u| = +-u</c> only where <c>u</c> is real, which a root need not make it:
        /// <c>x^2 + 1 = |x|</c> has roots at <c>+-0.618 i</c>, where <c>|x|</c> is <c>0.618</c>. So
        /// neither the search nor a split by the sign finds every root, and the search's near-copies
        /// of a root came back as roots: <c>x^2/|1 - x^2| = x</c> had <c>1.618 + 1.7e-9 i</c> beside
        /// <c>1.618</c>. https://github.com/asc-community/AngouriMath/issues/2139
        /// </remarks>
        internal static bool IsInsideAndOutsideAFunctionThatIsNotHolomorphic(Entity expr, Variable x)
            => IsInsideOne(expr, x) && IsOutsideThem(expr, x);

        /// <summary>
        /// Whether <paramref name="x"/> is inside a function that is not holomorphic somewhere in
        /// <paramref name="expr"/>.
        /// </summary>
        /// <remarks>
        /// Walked by hand, since the solver asks it of every equation it is given: enumerating
        /// <see cref="Entity.Nodes"/> allocates an iterator at each level, and that was 4.5 MB of
        /// the solve the kernel benchmark calls SolveHard, which has no such function in it.
        /// </remarks>
        private static bool IsInsideOne(Entity expr, Variable x)
        {
            if (IsNotHolomorphic(expr))
                return expr.ContainsNode(x);
            var children = expr.DirectChildren;
            for (var i = 0; i < children.Count; i++)
                if (IsInsideOne(children[i], x))
                    return true;
            return false;
        }

        /// <summary>
        /// Whether <paramref name="expr"/> is a polynomial in <paramref name="x"/> with real numeric coefficients
        /// once each modulus with <paramref name="x"/> in it is replaced by its argument, and each such argument is
        /// one too: the equations <see cref="SolveOverTheReals"/> splits into pieces that are polynomials. At least
        /// one modulus has <paramref name="x"/> in it.
        /// </summary>
        internal static bool IsAPolynomialInModuliOfPolynomials(Entity expr, Variable x)
        {
            var any = false;
            bool IsAPolynomial(Entity e)
                => TreeAnalyzer.TryGetPolynomial(e, x, out var monomials)
                   && monomials.Keys.All(power => power.Sign >= 0)
                   && monomials.Values.All(coefficient => !coefficient.ContainsNode(x) && coefficient.Evaled is Real);
            foreach (var node in expr.Nodes)
                if (node is Absf(var argument) && argument.ContainsNode(x))
                {
                    if (argument.Nodes.Any(inner => inner is Absf) || !IsAPolynomial(argument))
                        return false;
                    any = true;
                }
            return any && IsAPolynomial(expr.Replace(node => node is Absf(var argument) && argument.ContainsNode(x) ? argument : node));
        }

        private static bool IsNotHolomorphic(Entity node)
            => node is Absf or Signumf or Conjugatef or Ref or Imf or Argf;

        private static bool IsOutsideThem(Entity expr, Variable x)
            => expr == x || !IsNotHolomorphic(expr) && expr.DirectChildren.Any(child => IsOutsideThem(child, x));

        private static bool RealWhereverItIs(Entity expr, Variable x)
            => expr switch
            {
                _ when !expr.ContainsNode(x) => expr.Evaled is Real || expr.Evaled is Complex { ImaginaryPart.IsZero: true },
                Absf => true,
                Sumf(var augend, var addend) => RealWhereverItIs(augend, x) && RealWhereverItIs(addend, x),
                Minusf(var minuend, var subtrahend) => RealWhereverItIs(minuend, x) && RealWhereverItIs(subtrahend, x),
                Mulf(var multiplier, var multiplicand) => RealWhereverItIs(multiplier, x) && RealWhereverItIs(multiplicand, x),
                Divf(var dividend, var divisor) => RealWhereverItIs(dividend, x) && RealWhereverItIs(divisor, x),
                Powf(var @base, Integer) => RealWhereverItIs(@base, x),
                _ => false,
            };

        /// <summary>
        /// The roots of an equation with a <c>min</c> or a <c>max</c> of <paramref name="x"/> in it: those of the equation with <c>a</c> for
        /// <c>min(a, b)</c> where <c>a</c> is the smaller there, and those with <c>b</c> where <c>b</c> is. <see langword="null"/> where one of the two is
        /// not solved by finitely many numbers.
        /// </summary>
        /// <remarks>
        /// <c>min(a, b)</c> has a value for real <c>a</c> and <c>b</c> alone, so this holds over the complex numbers too.
        /// </remarks>
        internal static Set? SolveForEachOrder(Entity expr, Variable x)
            => expr.Vars.Count == 1 && HasAnOrder(expr) ? SolvedForEachOrder(expr, x) : null;

        // Apart, so that an equation without one pays for no closure.
        private static bool HasAnOrder(Entity expr)
        {
            foreach (var node in expr.Nodes)
                if (node is Minf or Maxf)
                    return true;
            return false;
        }

        private static Set? SolvedForEachOrder(Entity expr, Variable x)
        {
            var orders = expr.Nodes.Where(node => node is Minf or Maxf && node.ContainsNode(x)).Distinct().Take(MostOrders + 1).ToList();
            if (orders.Count is 0 or > MostOrders)
                return null;
            // One without another in it.
            var ordered = orders.First(node => !node.Nodes.Skip(1).Any(inner => inner is Minf or Maxf && inner.ContainsNode(x)));
            var (one, other) = ordered switch { Minf(var a, var b) => (a, b), Maxf(var a, var b) => (b, a), _ => (ordered, ordered) };
            var roots = new List<Entity>();
            foreach (var (taken, smaller, larger) in ordered is Minf ? new[] { (one, one, other), (other, other, one) } : new[] { (other, one, other), (one, other, one) })
            {
                if (AnalyticalEquationSolver.Solve(expr.Substitute(ordered, taken), x).InnerSimplified is not FiniteSet found || found.Any(static root => root.Vars.Any()))
                    return null;
                foreach (var root in found)
                    if (AreInOrder(smaller.Substitute(x, root).Evaled, larger.Substitute(x, root).Evaled))
                        roots.Add(root);
            }
            return new FiniteSet(roots);

            static bool AreInOrder(Entity smaller, Entity larger)
            {
                if (smaller is not Complex { IsFinite: true } low || larger is not Complex { IsFinite: true } high || !IsReal(low) || !IsReal(high))
                    return false;
                var (a, b) = (low.RealPart.EDecimal, high.RealPart.EDecimal);
                return a.Subtract(b).CompareTo(EDecimal.Max(EDecimal.One, a.Abs()).Multiply(Rounding)) <= 0;
            }

            static bool IsReal(Complex value)
                => value.ImaginaryPart.EDecimal.Abs().CompareTo(EDecimal.Max(EDecimal.One, value.RealPart.EDecimal.Abs()).Multiply(Rounding)) <= 0;
        }

        private const int MostOrders = 4;
        [ConstantField] private static readonly EDecimal Rounding = EDecimal.FromString("1E-60");

        /// <summary>
        /// The real <paramref name="x"/> at which <paramref name="expr"/> is zero, where every
        /// modulus in it with <paramref name="x"/> inside is of a polynomial with real
        /// coefficients whose real roots are found; <see langword="null"/> otherwise, or where a
        /// piece is not solved.
        /// </summary>
        /// <remarks>
        /// A polynomial keeps one sign between two neighbouring real roots, so its real roots are
        /// where a modulus of it can change from the argument to its negation, as a linear one's
        /// single root is. <c>x^2/|1 - x^2| = x</c> has kinks at -1 and 1, and on each piece an
        /// equation with no modulus, solved exactly; it was answered by a numerical search, in
        /// decimals and with two non-real numbers that solve nothing.
        /// https://github.com/asc-community/AngouriMath/issues/2139
        /// </remarks>
        internal static Set? SolveOverTheReals(Entity expr, Variable x)
        {
            // min(a, b) is (a + b - |a - b|) / 2 for real a and b. min(x, 10) = sqrt(x) went to Newton's method and was answered { 0, 1 }, without 100.
            expr = expr.Replace(node => node switch
            {
                Minf(var a, var b) when IsReal(a) && IsReal(b) => (a + b - new Absf(a - b)) / 2,
                Maxf(var a, var b) when IsReal(a) && IsReal(b) => (a + b + new Absf(a - b)) / 2,
                _ => node,
            });
            bool IsReal(Entity value) => TreeAnalyzer.IsRealValued(value, x);
            var moduli = new List<Entity>();
            var kinks = new List<Point>();
            foreach (var node in expr.Nodes)
            {
                if (node is not Absf(var argument) || !argument.ContainsNode(x))
                    continue;
                if (RealRootsOf(argument, x) is not { } roots)
                    return null;
                moduli.Add(argument);
                kinks.AddRange(roots);
            }
            if (moduli.Count == 0)
                return null;
            // In order, a kink that is another's point once; two whose order is not decided decline.
            kinks.Sort(static (left, right) => left.Value.EDecimal.CompareTo(right.Value.EDecimal));
            var ends = new List<Point>();
            foreach (var kink in kinks)
            {
                if (ends.Count > 0)
                {
                    var order = Compare(ends[^1], kink);
                    if (order is not { } sign || sign > 0)
                        return null;
                    if (sign == 0)
                        continue;
                }
                ends.Add(kink);
            }

            // The pieces between neighbouring kinks, closed where they end at one, and on each the
            // sign every modulus takes, read at a point inside it.
            Set answer = Set.Empty;
            Set whole = Set.Empty;
            Defined? defined = null;
            var taken = new List<Point>();
            for (var i = 0; i <= ends.Count; i++)
            {
                Point? left = i == 0 ? null : ends[i - 1];
                Point? right = i == ends.Count ? null : ends[i];
                Entity inside = ends.Count == 0 ? Integer.Zero
                    : i == 0 ? ends[0].Exact - 1 : i == ends.Count ? ends[^1].Exact + 1 : (ends[i - 1].Exact + ends[i].Exact) / 2;
                var signs = new Dictionary<Entity, bool>();
                foreach (var argument in moduli)
                    if (!signs.ContainsKey(argument))
                    {
                        // Not zero inside a piece, which no kink is in; read as 0, it is undecided.
                        if (SignOf(argument.Substitute(x, inside)) is not { } sign || sign == 0)
                            return null;
                        signs[argument] = sign > 0;
                    }
                var withoutModuli = expr.Replace(node => node is Absf(var argument) && signs.TryGetValue(argument, out var nonNegative)
                    ? (nonNegative ? argument : -argument)
                    : node).InnerSimplified;
                if (!withoutModuli.ContainsNode(x))
                {
                    switch (IsZero(withoutModuli))
                    {
                        case null:
                            return null;
                        case true:
                            if (WhereDefined(left, right, defined ??= Defined.Of(expr, x)) is not { } held)
                                return null;
                            answer = answer.Unite(held);
                            whole = whole.Unite(held);
                            break;
                    }
                    continue;
                }
                var solved = AnalyticalEquationSolver.Solve(withoutModuli, x);
                // An equation that holds everywhere on the piece has the whole piece for solutions:
                // |x - 1| + |x - 2| = 1 is every x from 1 to 2, the solver answering such an
                // identity with every number.
                if (solved == MathS.Sets.C)
                {
                    if (WhereDefined(left, right, defined ??= Defined.Of(expr, x)) is not { } held)
                        return null;
                    answer = answer.Unite(held);
                    whole = whole.Unite(held);
                    continue;
                }
                if (solved is not FiniteSet roots)
                    return null;
                // A root is left out only where it is decided not to be real, or decided to be outside
                // the piece. One read as neither was left out too, and the equation answered { }: with x
                // written 10^30 x, the decimals flushed the parts of the quartic's roots, near 10^-31,
                // and read them as complex numbers near 2.27. https://github.com/asc-community/AngouriMath/issues/2659
                if (ReadAll(roots) is not { } read)
                    return null;
                foreach (var root in read)
                {
                    if (root is null)
                        continue;
                    // A rational root the piece's equation is decided not to hold at stands in for a root
                    // that is missing, which the answer would be without: x^4 - 10 x^2 + x + 10^(-150) had
                    // 0 for its root near -10^(-150).
                    if (root.Exact is Rational && withoutModuli.Substitute(x, root.Exact).InnerSimplified is Rational { ERational.IsZero: false })
                        return null;
                    switch (Within(root, left, right))
                    {
                        case null:
                            return null;
                        case true:
                            // A finite set keys its members by their evaluations, and two roots a cancellation leaves
                            // within the rounding of each other evaluate alike: the roots near 10^-71 and -10^-71 of
                            // x^4 - 10 x^2 - |x| + 10^-70 were one member, and the answer lacked a root. Two such roots
                            // not shown to be one number decline. https://github.com/asc-community/AngouriMath/issues/2775
                            foreach (var other in taken)
                                if (other.Exact.Evaled == root.Exact.Evaled && Compare(other, root) != 0)
                                    return null;
                            taken.Add(root);
                            answer = answer.Unite(new FiniteSet(root.Exact));
                            break;
                    }
                }
            }
            // With a piece answered whole, a root of a piece beside it is not put back into the equation
            // over the reals by the caller, which checks a list of roots and not a union with an interval:
            // |x| + sqrt(x - 5) = x + sqrt(x - 5) has the root 0 on x < 0, where sqrt(x - 5) is not real.
            // So each root is checked here, and the answer is the whole pieces and the roots kept.
            if (defined is not null)
            {
                answer = whole;
                foreach (var root in taken)
                    switch (IsDefinedAt(root, defined))
                    {
                        case null:
                            return null;
                        case true:
                            answer = answer.Unite(new FiniteSet(root.Exact));
                            break;
                    }
            }
            return (Set)answer.InnerSimplified;
        }

        /// <summary>
        /// Whether the equation <paramref name="defined"/> was read from has a value at
        /// <paramref name="root"/>; null where that is not decided.
        /// </summary>
        private static bool? IsDefinedAt(Point root, Defined defined)
        {
            if (defined.Undefined is not { } undefined || defined.Holds is not { } holds)
                return null;
            foreach (var point in undefined)
                switch (Compare(point, root))
                {
                    case null:
                        return null;
                    case 0:
                        return false;
                }
            foreach (var set in holds)
                switch (MathS.Intersection(new FiniteSet(root.Exact), set).InnerSimplified)
                {
                    case FiniteSet { Count: 0 }:
                        return false;
                    case FiniteSet { Count: 1 }:
                        break;
                    default:
                        return null;
                }
            return true;
        }

        /// <summary>
        /// The part of the piece from <paramref name="left"/> to <paramref name="right"/> where the
        /// equation has a value, an end that is null being an infinity; <see langword="null"/> where
        /// that is not decided.
        /// </summary>
        /// <remarks>
        /// A piece on which the equation without its moduli holds everywhere is answered whole, and
        /// taking the moduli off can cancel a quotient: <c>x/|x| = 1</c> is <c>x/x = 1</c> for
        /// <c>x &gt;= 0</c>, which holds at 0, where <c>x/|x|</c> is 0/0. It was answered
        /// <c>[0; +oo)</c>. So the piece keeps only where the equation as it was asked is defined:
        /// an end, or a point inside, at which it has no value is left out, and a part of its
        /// condition of another shape is solved and the piece intersected with it.
        /// https://github.com/asc-community/AngouriMath/issues/2939
        /// </remarks>
        private static Set? WhereDefined(Point? left, Point? right, Defined defined)
        {
            if (defined.Undefined is not { } undefined || defined.Holds is not { } holds)
                return null;
            var closedLeft = left is not null;
            var closedRight = right is not null;
            List<Entity>? inside = null;
            foreach (var point in undefined)
                switch (Within(point, left, right))
                {
                    case null:
                        return null;
                    case true:
                        if (left is not null && Compare(point, left) == 0)
                            closedLeft = false;
                        else if (right is not null && Compare(point, right) == 0)
                            closedRight = false;
                        else
                            (inside ??= new()).Add(point.Exact);
                        break;
                }
            Set piece = new Interval(left?.Exact ?? Real.NegativeInfinity, closedLeft, right?.Exact ?? Real.PositiveInfinity, closedRight);
            if (inside is not null)
                piece = MathS.SetSubtraction(piece, new FiniteSet(inside));
            foreach (var set in holds)
                piece = MathS.Intersection(piece, set);
            return piece;
        }

        /// <summary>
        /// Where an equation has a value over the reals, read off <see cref="Entity.DomainConditionIn"/>
        /// once: the real points at which a part <c>not u = v</c> is false, and what each other part
        /// with <c>x</c> in it is solved to. Either is null where it is not found: the zeros of
        /// <c>u - v</c> not finitely many numbers each decided real or not, or a part declined or
        /// solved only to a condition.
        /// </summary>
        private sealed class Defined
        {
            private Defined(List<Point>? undefined, List<Set>? holds)
            {
                Undefined = undefined;
                Holds = holds;
            }

            internal List<Point>? Undefined { get; }

            internal List<Set>? Holds { get; }

            internal static Defined Of(Entity expr, Variable x)
            {
                var undefined = new List<Point>();
                var holds = new List<Set>();
                var pending = new Stack<Entity>();
                pending.Push(expr.DomainConditionIn(Core.Domain.Real));
                while (pending.Count > 0)
                    switch (pending.Pop())
                    {
                        case Andf(var leftPart, var rightPart):
                            pending.Push(leftPart);
                            pending.Push(rightPart);
                            break;
                        case var part when !part.ContainsNode(x):
                            break;
                        case Notf(Equalsf(var leftSide, var rightSide)):
                            if (AnalyticalEquationSolver.Solve(leftSide - rightSide, x).InnerSimplified is not FiniteSet zeros
                                || zeros.Any(zero => zero.Vars.Any()) || ReadAll(zeros) is not { } read)
                                return new(null, holds);
                            foreach (var zero in read)
                                if (zero is not null)
                                    undefined.Add(zero);
                            break;
                        case var part:
                            if (StatementSolver.Solved(part, x) is not { } solved || solved.Nodes.Any(node => node is ConditionalSet))
                                return new(undefined, null);
                            holds.Add(solved);
                            break;
                    }
                return new(undefined, holds);
            }
        }

        /// <summary>
        /// The real roots of <paramref name="argument"/>, exact and with their values, where it is a
        /// polynomial in <paramref name="x"/> with real numeric coefficients whose roots the solver
        /// finds and each is decided real or not; <see langword="null"/> otherwise.
        /// </summary>
        private static List<Point>? RealRootsOf(Entity argument, Variable x)
        {
            if (TreeAnalyzer.TryGetPolyLinear(argument, x, out var slope, out var intercept))
                return !intercept.ContainsNode(x) && slope.Evaled is Real { IsZero: false }
                    && (-intercept / slope).InnerSimplified is Real kink
                    ? new() { new(kink, kink) }
                    : null;
            if (!TreeAnalyzer.TryGetPolynomial(argument, x, out var monomials)
                || monomials.Count == 0
                || monomials.Keys.Any(power => power.Sign < 0)
                || monomials.Values.Any(coefficient => coefficient.ContainsNode(x) || coefficient.Evaled is not Real))
                return null;
            if (AnalyticalEquationSolver.Solve(argument, x) is not FiniteSet roots)
                return null;
            // A kink left out is two pieces read as one, with the sign of a modulus wrong on part of it.
            if (ReadAll(roots) is not { } read)
                return null;
            var real = new List<Point>();
            foreach (var root in read)
                if (root is not null)
                    real.Add(root);
            return real;
        }

        /// <summary>
        /// A real number, as it is written and as it evaluates without the exponent floor.
        /// </summary>
        private sealed class Point
        {
            internal Point(Entity exact, Real value, EDecimal? scale = null)
            {
                Exact = exact;
                Value = value;
                Scale = scale ?? value.EDecimal.Abs();
            }

            internal Entity Exact { get; }

            internal Real Value { get; }

            /// <summary>
            /// The size the rounding of <see cref="Value"/> is beside: the largest of the roots it was
            /// found with, which a formula computes it from. A root near 10^-150 beside roots near 3 is
            /// what is left of terms near 3 cancelling, and its last hundred digits are rounding.
            /// </summary>
            internal EDecimal Scale { get; }

            private Numerics.PreciseComplexInterval? enclosure;
            private int digits;

            /// <summary>
            /// An enclosure of the exact value in <paramref name="precision"/> digits, or null where the
            /// interval evaluator finds none, as at a cut its interval straddles.
            /// </summary>
            internal Numerics.PreciseComplexInterval? Enclosure(int precision)
            {
                if (digits != precision)
                {
                    enclosure = Numerics.PreciseEvaluation.Of(Exact, precision);
                    digits = precision;
                }
                return enclosure;
            }
        }

        /// <summary>The digits an enclosure is computed in, in turn, until it decides.</summary>
        [AngouriMath.Core.ConstantField]
        private static readonly int[] EnclosureDigits = { 40, 80 };

        /// <summary>
        /// Each of <paramref name="roots"/> as a real <see cref="Point"/>, or null where it is decided
        /// not to be real; <see langword="null"/> where one of them is neither.
        /// </summary>
        /// <remarks>
        /// Not real where an enclosure of it is off the real line. Real where it evaluates, without the
        /// exponent floor, to a real number, or to one whose imaginary part is the rounding of the
        /// roots' size; and, where no enclosure is found, not real where its imaginary part is clear of
        /// that rounding. The last two read decimals: a temporary reading before v3, which decides it
        /// exactly. https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// </remarks>
        private static List<Point?>? ReadAll(FiniteSet roots)
        {
            var values = new List<(Entity Root, Complex Value)>();
            using (MathS.Settings.DecimalPrecisionContext.Set(InternalAMExtensions.WithUnboundedExponents(MathS.Settings.DecimalPrecisionContext.Value)))
                foreach (var root in roots)
                {
                    if (root.Evaled is not Complex { IsFinite: true } value)
                        return null;
                    values.Add((root, value));
                }
            var scale = EDecimal.Zero;
            foreach (var (_, value) in values)
                scale = EDecimal.Max(scale, EDecimal.Max(value.RealPart.EDecimal.Abs(), value.ImaginaryPart.EDecimal.Abs()));
            var read = new List<Point?>();
            foreach (var (root, value) in values)
            {
                // True where an enclosure is off the real line, false where one is on it.
                bool? offTheLine = null;
                var found = false;
                foreach (var precision in EnclosureDigits)
                    if (Numerics.PreciseEvaluation.Of(root, precision) is { } enclosure)
                    {
                        found = true;
                        if (enclosure.Im.Low.Sign > 0 || enclosure.Im.High.Sign < 0)
                            offTheLine = true;
                        else if (enclosure.Im.IsZero)
                            offTheLine = false;
                        if (offTheLine is not null)
                            break;
                    }
                if (offTheLine is true)
                    read.Add(null);
                else if (offTheLine is false || value is Real || value.ImaginaryPart.EDecimal.IsZero)
                    read.Add(new(root, value.RealPart, scale));
                else if (!found && IsClearOfZero(value.ImaginaryPart.EDecimal, scale, besideOne: false))
                    read.Add(null);
                else
                    return null;
            }
            return read;
        }

        /// <summary>
        /// The sign of <paramref name="left"/> less <paramref name="right"/>, or null where it is not
        /// decided: by their exact values where both are rational, by enclosures of them where those
        /// are apart, as 0 where they are written alike; and where no enclosure is found, by their
        /// decimals, beside the size of the roots they were found with.
        /// </summary>
        private static int? Compare(Point left, Point right)
        {
            if (left.Exact == right.Exact)
                return 0;
            if (left.Exact is Rational exactLeft && right.Exact is Rational exactRight)
                return exactLeft.ERational.CompareTo(exactRight.ERational);
            var enclosed = false;
            foreach (var precision in EnclosureDigits)
            {
                if (left.Enclosure(precision) is not { } a || right.Enclosure(precision) is not { } b)
                    continue;
                enclosed = true;
                if (a.Re.High.CompareTo(b.Re.Low) < 0)
                    return -1;
                if (a.Re.Low.CompareTo(b.Re.High) > 0)
                    return 1;
            }
            if ((left.Exact - right.Exact).InnerSimplified is Integer { IsZero: true })
                return 0;
            if (enclosed)
                return null;
            var difference = left.Value.EDecimal.Subtract(right.Value.EDecimal);
            return IsClearOfZero(difference, EDecimal.Max(left.Scale, right.Scale), besideOne: false) ? difference.Sign : null;
        }

        /// <summary>
        /// Whether <paramref name="root"/> is between <paramref name="left"/> and
        /// <paramref name="right"/>, an end that is null being an infinity; null where that is not decided.
        /// </summary>
        private static bool? Within(Point root, Point? left, Point? right)
        {
            if (left is not null)
                switch (Compare(root, left))
                {
                    case null: return null;
                    case < 0: return false;
                }
            if (right is not null)
                switch (Compare(root, right))
                {
                    case null: return null;
                    case > 0: return false;
                }
            return true;
        }

        /// <summary>
        /// The sign of <paramref name="value"/>, a real number, or null where it is not decided:
        /// exactly where it is rational, and otherwise by an enclosure of it, or by its decimal without
        /// the exponent floor where no enclosure is found.
        /// </summary>
        private static int? SignOf(Entity value)
        {
            value = value.InnerSimplified;
            if (value is Rational exact)
                return exact.ERational.Sign;
            Complex number;
            using (MathS.Settings.DecimalPrecisionContext.Set(InternalAMExtensions.WithUnboundedExponents(MathS.Settings.DecimalPrecisionContext.Value)))
                if (value.Evaled is not Complex { IsFinite: true } evaluated)
                    return null;
                else
                    number = evaluated;
            var point = new Point(value, number.RealPart);
            return number.ImaginaryPart.EDecimal.IsZero ? Compare(point, new(Integer.Zero, Integer.Zero)) : null;
        }

        /// <summary>
        /// Whether <paramref name="constant"/> is zero, or null where that is not decided: exactly where
        /// it is rational, not zero where an enclosure of it is clear of zero, and zero where it
        /// evaluates to 0 without the exponent floor, two decimals that agree being equal as they are
        /// in a comparison. https://github.com/asc-community/AngouriMath/issues/1376
        /// </summary>
        private static bool? IsZero(Entity constant)
        {
            if (constant is Rational exact)
                return exact.ERational.IsZero;
            foreach (var precision in EnclosureDigits)
                if (Numerics.PreciseEvaluation.Of(constant, precision) is { } enclosure
                    && (!enclosure.Re.ContainsZero || !enclosure.Im.ContainsZero))
                    return false;
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(InternalAMExtensions.WithUnboundedExponents(MathS.Settings.DecimalPrecisionContext.Value));
            return constant.Evaled is Complex { IsZero: true } ? true : null;
        }

        /// <summary>
        /// The complex <paramref name="x"/> at which <paramref name="expr"/> is zero, where it is
        /// made by arithmetic and whole powers from <paramref name="x"/>, rational numbers, and
        /// moduli, signums, conjugates, real and imaginary parts of such expressions;
        /// <see langword="null"/> otherwise, or where the roots are not finitely many or not
        /// found exactly.
        /// </summary>
        /// <remarks>
        /// <para>
        /// With <c>x = a + b i</c> for real <c>a</c> and <c>b</c>, and each modulus <c>|u|</c> a
        /// real <c>t</c>, not negative, with <c>t^2 = (Re u)^2 + (Im u)^2</c>, the real and the
        /// imaginary part of the equation and one equation for each modulus are polynomial
        /// equations in as many unknowns, solved exactly by a Groebner basis. The roots are the
        /// solutions with <c>a</c>, <c>b</c> and every <c>t</c> real and no <c>t</c> negative.
        /// <c>x |x| = 4</c> is <c>a t = 4</c>, <c>b t = 0</c> and <c>t^2 = a^2 + b^2</c>, so
        /// <c>t = 2</c> and <c>x = 2</c>; and <c>x^2 + 1 = |x|</c> has the roots <c>+-0.618 i</c>,
        /// which no split by the sign of <c>x</c> finds.
        /// https://github.com/asc-community/AngouriMath/issues/2139
        /// </para>
        /// <para>
        /// A signum <c>sgn(u)</c> is <c>u / |u|</c> where <c>u</c> is not zero and <c>0</c> where
        /// it is, so each is solved in both cases: <c>x + sgn(x) = 3</c> is <c>{ 2 }</c> where
        /// <c>x</c> is not zero, and has no root where it is. An argument is not taken, since it
        /// is not a polynomial in the parts.
        /// </para>
        /// </remarks>
        internal static Set? SolveOverTheComplexNumbers(Entity expr, Variable x)
        {
            if (expr.Vars.Any(variable => variable != x))
                return null;
            var signums = expr.Nodes.OfType<Signumf>().Select(signum => signum.Argument).Distinct().ToList();
            if (signums.Count > MostSignums)
                return null;
            var roots = new List<Entity>();
            for (var zero = 0; zero < 1 << signums.Count; zero++)
            {
                var zeroed = signums.Where((_, i) => (zero >> i & 1) == 1).ToList();
                if (RootsWhereZero(expr, x, zeroed) is not { } found)
                    return null;
                roots.AddRange(found);
            }
            return (Set)new FiniteSet(roots).InnerSimplified;
        }

        /// <summary>The most signums an equation solved in the parts of x has, each doubling the systems to solve.</summary>
        private const int MostSignums = 2;

        /// <summary>
        /// The roots of <paramref name="expr"/> at which every argument of a signum in
        /// <paramref name="zeroed"/> is zero and every other is not; <see langword="null"/> where
        /// they are not found.
        /// </summary>
        private static List<Entity>? RootsWhereZero(Entity expr, Variable x, List<Entity> zeroed)
        {
            var taken = new List<Variable> { x };
            var a = Variable.CreateTemp(taken);
            taken.Add(a);
            var b = Variable.CreateTemp(taken);
            taken.Add(b);
            var splitter = new Splitter(x, a, b, taken);
            var where = expr.Replace(node => node is Signumf(var argument) && zeroed.Contains(argument) ? Integer.Zero : node);
            if (splitter.Split(where) is not { } parts)
                return null;
            var equations = new List<Entity>(splitter.Equations) { parts.Real, parts.Imaginary };
            foreach (var argument in zeroed)
            {
                if (splitter.Split(argument) is not { } zero)
                    return null;
                equations.Add(zero.Real);
                equations.Add(zero.Imaginary);
            }
            var unknowns = new List<Variable>(splitter.Moduli.Values) { b, a };
            if (!IsSmallEnoughToSolve(equations, unknowns))
                return null;
            if (!Groebner.GroebnerSystemSolver.TrySolve(equations, unknowns, out var solutions))
                return null;
            var roots = new List<Entity>();
            if (solutions is null)
                return roots;
            var ofSignums = new HashSet<Variable>(splitter.Signums.Select(argument => splitter.Moduli[argument]));
            // The rows are read, and the roots put back, without the decimals' exponent floor, under which a value
            // flushes to 0: for x written 10^30 x the parts of a root are near 10^-31, and the products the residual is
            // made of fall under ten to the minus a hundred. https://github.com/asc-community/AngouriMath/issues/2650
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(InternalAMExtensions.WithUnboundedExponents(MathS.Settings.DecimalPrecisionContext.Value));

            for (var row = 0; row < solutions.RowCount; row++)
            {
                var kept = true;
                for (var column = 0; column < unknowns.Count; column++)
                {
                    if (!TryReadReal(solutions[row, column], out var value))
                        return null;
                    // Each unknown is real, and a modulus is not negative, nor zero where it is the
                    // modulus a signum divides by.
                    if (value is null)
                        kept = false;
                    else if (column < unknowns.Count - 2 && (value.IsNegative || value.IsZero && ofSignums.Contains(unknowns[column])))
                    {
                        if (!value.IsZero && !IsClearOfZero(value.EDecimal, value.EDecimal))
                            return null;
                        kept = false;
                    }
                }
                if (!kept)
                    continue;
                var real = solutions[row, unknowns.Count - 1];
                var imaginary = solutions[row, unknowns.Count - 2];
                var root = (imaginary.Evaled is Integer { IsZero: true } ? real : real + imaginary * Complex.ImaginaryOne).Simplify();
                // The system has the equation with its denominators cleared, so a root of it can
                // be a pole of the equation as written, where it has no value.
                switch (expr.Substitute(x, root).Evaled)
                {
                    case Rational { IsZero: true }:
                    case Complex { IsFinite: true } residual when residual is not Rational && residual.IsZero:
                        roots.Add(root);
                        break;
                    case Real { IsNaN: true }:
                    case Complex { IsFinite: false }:
                        break;
                    default:
                        return null;
                }
            }
            return roots;
        }

        /// <summary>The most solutions, counted by Bezout's bound, of a system solved for the parts of x.</summary>
        /// <remarks>
        /// The system for <c>x^2/|1 - x^2| = x</c> has degrees 2, 2 and 4, a bound of 16, and is
        /// solved in a tenth of a second; the one for <c>x^5 = |x| + 1</c> has 5, 5 and 2, a
        /// bound of 50, and spent 1.3 seconds before it was declined, and <c>x^7 = |x| + 1</c>
        /// more than twenty.
        /// </remarks>
        private const int MostSolutions = 32;

        /// <summary>
        /// Whether <paramref name="equations"/> are polynomials over <c>Q</c> in
        /// <paramref name="unknowns"/> with a product of degrees no more than
        /// <see cref="MostSolutions"/>.
        /// </summary>
        private static bool IsSmallEnoughToSolve(List<Entity> equations, List<Variable> unknowns)
        {
            var index = new Dictionary<Variable, int>();
            for (var i = 0; i < unknowns.Count; i++)
                index[unknowns[i]] = i;
            var bound = 1;
            foreach (var equation in equations)
            {
                if (Functions.MultivariatePolynomial.TryParse(equation, index) is not { } polynomial)
                    return false;
                if (polynomial.IsZero)
                    continue;
                bound *= polynomial.Degree;
                if (bound > MostSolutions)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Reads <paramref name="value"/> as a real number, <see langword="null"/> where it is not
        /// one; <see langword="false"/> where that is not decided, as where its imaginary part is
        /// too small to be told from rounding.
        /// </summary>
        private static bool TryReadReal(Entity value, out Real? real)
        {
            real = null;
            switch (value.Evaled)
            {
                case Real { IsFinite: true } number:
                    real = number;
                    return true;
                case Complex { IsFinite: true } complex when complex.ImaginaryPart.IsZero:
                    real = complex.RealPart;
                    return true;
                // Beside the value's own size, not beside 1: a root near 10^-31, as the system for the parts of x has
                // where x is written 10^30 x, has parts of that size, and its imaginary part 7e-31 against the floor
                // of 1e-30 that max(1, |re|) set was not told from rounding, and declined the equation.
                // https://github.com/asc-community/AngouriMath/issues/2650
                case Complex { IsFinite: true } complex:
                    return IsClearOfZero(complex.ImaginaryPart.EDecimal,
                        EDecimal.Max(complex.RealPart.EDecimal.Abs(), complex.ImaginaryPart.EDecimal.Abs()), besideOne: false);
                default:
                    return false;
            }
        }

        /// <summary>
        /// Whether <paramref name="part"/> is too large, beside <paramref name="scale"/>, to be
        /// what rounding leaves of a zero.
        /// </summary>
        private static bool IsClearOfZero(EDecimal part, EDecimal scale, bool besideOne = true)
            => part.Abs().CompareTo(EDecimal.FromString("1E-30").Multiply(besideOne ? EDecimal.Max(EDecimal.One, scale.Abs()) : scale.Abs())) > 0;

        /// <summary>
        /// An expression as <c>(Real + Imaginary i) / Denominator</c>, each of the three real
        /// wherever the real unknowns are.
        /// </summary>
        private sealed record Parts(Entity Real, Entity Imaginary, Entity Denominator);

        /// <summary>
        /// Writes an expression in <c>x = a + b i</c> as its <see cref="Parts"/>, polynomials in
        /// <c>a</c>, <c>b</c> and one real unknown for each modulus, with the equation that
        /// defines each in <see cref="Equations"/>.
        /// </summary>
        private sealed class Splitter
        {
            /// <summary>The highest whole power taken apart, past which the parts are too large to solve.</summary>
            private const int HighestPower = 16;

            private readonly Variable x;
            private readonly Parts ofX;
            private readonly List<Variable> taken;

            internal Splitter(Variable x, Variable a, Variable b, List<Variable> taken)
            {
                this.x = x;
                ofX = new(a, b, Integer.One);
                this.taken = taken;
            }

            /// <summary>The unknown standing for each modulus, by its argument.</summary>
            internal Dictionary<Entity, Variable> Moduli { get; } = new();

            internal List<Entity> Equations { get; } = new();

            /// <summary>The arguments of the signums, each split as itself over its modulus.</summary>
            internal HashSet<Entity> Signums { get; } = new();

            internal Parts? Split(Entity expr)
                => expr switch
                {
                    _ when expr == x => ofX,
                    Variable => null,
                    Rational => new(expr, Integer.Zero, Integer.One),
                    Complex { RealPart: Rational real, ImaginaryPart: Rational imaginary } => new(real, imaginary, Integer.One),
                    Sumf(var augend, var addend) => Split(augend) is { } left && Split(addend) is { } right ? Add(left, right, Plus) : null,
                    Minusf(var minuend, var subtrahend) => Split(minuend) is { } left && Split(subtrahend) is { } right ? Add(left, right, Less) : null,
                    Mulf(var multiplier, var multiplicand) => Split(multiplier) is { } left && Split(multiplicand) is { } right ? Multiply(left, right) : null,
                    Divf(var dividend, var divisor) => Split(dividend) is { } left && Split(divisor) is { } right ? Divide(left, right) : null,
                    Powf(var @base, Integer exponent) when exponent.EInteger.Abs().CompareTo(HighestPower) <= 0
                        => Split(@base) is { } parts ? Power(parts, exponent.EInteger.ToInt32Checked()) : null,
                    Absf(var argument) => Split(argument) is { } parts ? Modulus(argument, parts) : null,
                    // Where its argument is not zero, which is the case it is split in.
                    Signumf(var argument) => Split(argument) is { } parts ? Divide(parts, Signum(argument, parts)) : null,
                    Conjugatef(var argument) => Split(argument) is { } parts ? new(parts.Real, Less(Integer.Zero, parts.Imaginary), parts.Denominator) : null,
                    Ref(var argument) => Split(argument) is { } parts ? new(parts.Real, Integer.Zero, parts.Denominator) : null,
                    Imf(var argument) => Split(argument) is { } parts ? new(parts.Imaginary, Integer.Zero, parts.Denominator) : null,
                    _ when !expr.ContainsNode(x) && expr.Evaled is Rational value => new(value, Integer.Zero, Integer.One),
                    _ => null,
                };

            private Parts Signum(Entity argument, Parts parts)
            {
                Signums.Add(argument);
                return Modulus(argument, parts);
            }

            private Parts Modulus(Entity argument, Parts parts)
            {
                if (!Moduli.TryGetValue(argument, out var modulus))
                {
                    modulus = Variable.CreateTemp(taken);
                    taken.Add(modulus);
                    Moduli[argument] = modulus;
                    Equations.Add(Less(
                        Times(Times(modulus, modulus), Times(parts.Denominator, parts.Denominator)),
                        Plus(Times(parts.Real, parts.Real), Times(parts.Imaginary, parts.Imaginary))));
                }
                return new(modulus, Integer.Zero, Integer.One);
            }

            private static Parts Add(Parts left, Parts right, System.Func<Entity, Entity, Entity> add)
                => left.Denominator == right.Denominator
                    ? new(add(left.Real, right.Real), add(left.Imaginary, right.Imaginary), left.Denominator)
                    : new(
                        add(Times(left.Real, right.Denominator), Times(right.Real, left.Denominator)),
                        add(Times(left.Imaginary, right.Denominator), Times(right.Imaginary, left.Denominator)),
                        Times(left.Denominator, right.Denominator));

            private static Parts Multiply(Parts left, Parts right)
                => new(
                    Less(Times(left.Real, right.Real), Times(left.Imaginary, right.Imaginary)),
                    Plus(Times(left.Real, right.Imaginary), Times(left.Imaginary, right.Real)),
                    Times(left.Denominator, right.Denominator));

            // (p + q i) / d divided by (r + s i) / e is (p + q i)(r - s i) e / (d (r^2 + s^2)).
            private static Parts Divide(Parts left, Parts right)
                => IsZero(right.Imaginary)
                    ? new(Times(left.Real, right.Denominator), Times(left.Imaginary, right.Denominator), Times(left.Denominator, right.Real))
                    : new(
                        Times(Plus(Times(left.Real, right.Real), Times(left.Imaginary, right.Imaginary)), right.Denominator),
                        Times(Less(Times(left.Imaginary, right.Real), Times(left.Real, right.Imaginary)), right.Denominator),
                        Times(left.Denominator, Plus(Times(right.Real, right.Real), Times(right.Imaginary, right.Imaginary))));

            private static Parts Power(Parts parts, int exponent)
            {
                Parts result = new(Integer.One, Integer.Zero, Integer.One);
                var square = parts;
                for (var remaining = System.Math.Abs(exponent); remaining > 0; remaining >>= 1)
                {
                    if ((remaining & 1) == 1)
                        result = Multiply(result, square);
                    if (remaining > 1)
                        square = Multiply(square, square);
                }
                return exponent < 0 ? Divide(new(Integer.One, Integer.Zero, Integer.One), result) : result;
            }

            private static bool IsZero(Entity part) => part is Integer { IsZero: true };

            private static Entity Times(Entity left, Entity right)
                => IsZero(left) || IsZero(right) ? Integer.Zero
                    : left == Integer.One ? right
                    : right == Integer.One ? left
                    : left * right;

            private static Entity Plus(Entity left, Entity right)
                => IsZero(left) ? right : IsZero(right) ? left : left + right;

            private static Entity Less(Entity left, Entity right)
                => IsZero(right) ? left : left - right;
        }
    }
}
