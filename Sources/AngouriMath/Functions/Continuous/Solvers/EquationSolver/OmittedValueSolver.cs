//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Functions.Algebra.AnalyticalSolving
{
    /// <summary>
    /// An equation in <c>x</c> only through one function <c>F(u)</c>, every root of which, as an
    /// equation in <c>F(u)</c>, is a value <c>F</c> never takes: it has no roots.
    /// <c>tan(arcsin(x)) = i</c> is <c>{ }</c>. https://github.com/asc-community/AngouriMath/issues/2763
    /// </summary>
    /// <remarks>
    /// <para>
    /// The values each function omits at every finite argument <c>w</c>:
    /// <c>tan(w) = i</c> is <c>e^(2 i w) = 0</c> and <c>tan(w) = -i</c> is <c>e^(-2 i w) = 0</c>, and
    /// <c>cotan</c> the same, so both omit <c>i</c> and <c>-i</c>; <c>sec</c> and <c>cosec</c>, one over
    /// a finite number, omit 0; and <c>b^w = e^(w ln(b))</c> omits 0 for a number <c>b</c> that is
    /// not 0.
    /// </para>
    /// <para>
    /// The equation <c>tan(t) = i</c> is already answered <c>{ }</c>, and the replacement of the inner
    /// subtree finds that. But the spellings tried after it, <c>x / cos(arcsin(x)) = i</c> among them,
    /// went on to Newton's method, which answered points of size 10^8 where
    /// <c>x - i cos(arcsin(x))</c> is <c>1 / (2x)</c>, under its tolerance but not 0. Answered here,
    /// before any spelling, the equation is never searched.
    /// </para>
    /// </remarks>
    internal static class OmittedValueSolver
    {
        /// <summary>
        /// <see cref="Set.Empty"/> where <paramref name="expr"/> <c>= 0</c> is such an equation,
        /// otherwise <see langword="null"/>.
        /// </summary>
        internal static Set? Solve(Entity expr, Variable x)
        {
            // Only numbers besides x, so that only numbers are left besides t: a tan(x^2) = i a holds
            // everywhere at a = 0. Asked first, as it is the cheapest: most equations with a parameter
            // end here, before any node is looked at.
            foreach (var variable in expr.Vars)
                if (variable != x)
                    return null;
            int? occurrences = null;
            foreach (var node in expr.Nodes)
            {
                if (OmittedValues(node, x) is not { } omitted
                    || expr.CountNode(node) * node.CountNode(x) != (occurrences ??= expr.CountNode(x)))
                    continue;
                var t = Variable.CreateTemp(expr.Vars);
                var inT = expr.Substitute(node, t);
                // A polynomial all of whose roots are omitted values vanishes at one of them; most do not,
                // and are let go before their roots are looked for.
                if (!IsPolynomialIn(inT, t)
                    || !omitted.Any(value => inT.Substitute(t, value).Evaled is Complex { IsZero: true })
                    || PolynomialSolver.SolveAsPolynomial(inT, t, out var isIdentity) is not { } roots
                    || isIdentity)
                    return null;
                var all = roots.Select(root => root.InnerSimplified).ToList();
                return all.Count > 0 && all.All(root => omitted.Any(value => IsExactly(root, value)))
                    ? Set.Empty : null;
            }
            return null;
        }

        /// <summary>
        /// Whether <paramref name="expr"/> is written as a polynomial in <paramref name="t"/>: sums,
        /// differences and products of it, its whole powers, and quotients by what does not contain it.
        /// A quotient by <c>t</c> could have its roots cancelled or added, and a polynomial's roots are
        /// all of its roots. <c>tanh(u) = -1</c> is <c>(t - 1) / (t + 1) = -1</c> in <c>t = e^(2u)</c>, and is
        /// left to the solvers after this.
        /// </summary>
        private static bool IsPolynomialIn(Entity expr, Variable t)
            => !expr.ContainsNode(t) || expr switch
            {
                Variable when expr == t => true,
                Sumf(var a, var b) => IsPolynomialIn(a, t) && IsPolynomialIn(b, t),
                Minusf(var a, var b) => IsPolynomialIn(a, t) && IsPolynomialIn(b, t),
                Mulf(var a, var b) => IsPolynomialIn(a, t) && IsPolynomialIn(b, t),
                Divf(var a, var b) => !b.ContainsNode(t) && IsPolynomialIn(a, t),
                Powf(var a, Integer { EInteger: var n }) => n.Sign > 0 && IsPolynomialIn(a, t),
                _ => false,
            };

        /// <summary>
        /// The values <paramref name="node"/>'s function never takes, where the node has
        /// <paramref name="x"/> in its argument; otherwise <see langword="null"/>.
        /// </summary>
        private static Complex[]? OmittedValues(Entity node, Variable x)
            => node switch
            {
                Tanf(var argument) when argument.ContainsNode(x) => new[] { Complex.ImaginaryOne, Complex.MinusImaginaryOne },
                Cotanf(var argument) when argument.ContainsNode(x) => new[] { Complex.ImaginaryOne, Complex.MinusImaginaryOne },
                Secantf(var argument) when argument.ContainsNode(x) => new Complex[] { Integer.Zero },
                Cosecantf(var argument) when argument.ContainsNode(x) => new Complex[] { Integer.Zero },
                Powf(var @base, var power) when power.ContainsNode(x) && IsNonZeroConstant(@base) => new Complex[] { Integer.Zero },
                _ => null,
            };

        /// <summary>
        /// A base known not to be 0 without evaluating it: an exact number that is not 0, or
        /// <c>e</c> or <c>pi</c>.
        /// </summary>
        private static bool IsNonZeroConstant(Entity @base)
            => @base == MathS.e || @base == MathS.pi
               || @base is Complex number && IsExact(number) && !number.IsZero;

        private static bool IsExact(Complex number)
            => number.RealPart is Rational && number.ImaginaryPart is Rational;

        /// <summary>Whether <paramref name="root"/> is the number <paramref name="value"/>, compared exactly.</summary>
        private static bool IsExactly(Entity root, Complex value)
            => root is Complex number && IsExact(number)
               && ((Rational)number.RealPart).ERational.CompareTo(((Rational)value.RealPart).ERational) == 0
               && ((Rational)number.ImaginaryPart).ERational.CompareTo(((Rational)value.ImaginaryPart).ERational) == 0;
    }
}
