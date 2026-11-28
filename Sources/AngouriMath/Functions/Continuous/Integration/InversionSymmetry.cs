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

namespace AngouriMath.Functions.Algebra
{
    /// <summary>
    /// A definite integral over <c>[0, +oo)</c> of <c>ln(x) R(x)</c>, <c>R</c> rational with <c>R(a^2/x) a^2 / x^2 = R(x)</c>
    /// for some <c>a &gt; 0</c>. With <c>a = 1</c> it is 0: the substitution <c>x -> 1/x</c> maps the range onto itself
    /// and the integrand <c>ln(x) R(x) dx</c> onto <c>-ln(x) R(x) dx</c>, so the integral is its own negative. Otherwise
    /// it is <c>ln(a)</c> times the integral of <c>R</c>.
    /// </summary>
    /// <remarks>
    /// The integrand of <c>ln(x)/(1 + x^2)</c> has no elementary antiderivative, and the integral was left unevaluated.
    /// The symmetry says nothing of an integral that diverges, and <c>ln(x)/x</c> has it, so the integral must also be
    /// shown to converge: at 0, where <c>ln(x)</c> is integrable, <c>R</c> must be finite; at <c>+oo</c> it must fall
    /// like <c>x^-2</c> at least, the denominator's degree above the numerator's by two; and in between the denominator
    /// must have no zero. https://github.com/asc-community/AngouriMath/issues/2638
    /// </remarks>
    internal static class InversionSymmetry
    {
        internal static Entity? OverTheHalfLine(Entity expr, Variable x, Entity from, Entity to)
        {
            if (from.Evaled is not Integer { IsZero: true } || to.Evaled is not Real { EDecimal: var upper } || !upper.IsPositiveInfinity())
                return null;
            var logarithm = MathS.Ln(x);
            if (!expr.ContainsNode(logarithm))
                return null;
            // expr as ln(x) R(x), with no other ln(x) in it.
            var standIn = Variable.CreateUnique(expr, "u");
            var linear = expr.Substitute(logarithm, standIn);
            var rational = linear.Differentiate(standIn).Simplify();
            rational = Bare(rational);
            if (rational.ContainsNode(standIn) || rational.Vars.Any(variable => variable != x)
                || rational.Nodes.Any(node => node is Logf or Powf(_, not Integer))
                || Bare((linear - rational * standIn).Simplify()) != Integer.Zero)
                return null;
            if (rational is not Divf(var numerator, var denominator)
                || Degree(numerator, x) is not { } numeratorDegree || Degree(denominator, x) is not { } denominatorDegree
                || denominatorDegree < numeratorDegree + 2)
                return null;
            if (denominator.Substitute(x, 0).Evaled is not Complex { IsZero: false } atZero)
                return null;
            var zeros = new List<(Entity At, Real Value)>();
            if (!AntiderivativeBreaks.ZerosOf(denominator, x, Integer.Zero, Real.PositiveInfinity, zeros) || zeros.Count > 0)
                return null;
            // The scale a^2 that x -> a^2/x would have to keep: the product of the denominator's roots in modulus is
            // |D(0) / lead(D)|, and a symmetric denominator has it a^(2 deg D). With a = 1 the integral is 0; otherwise
            // x = a t turns it into ln(a) times the integral of R, plus the integral of ln(t) R(a t) a dt, which is 0:
            // ln(x)/(4 + x^2) over [0, +oo) is ln(2) pi/4.
            if (LeadingCoefficient(denominator, x, denominatorDegree) is not { } leading)
                return null;
            var squareOfTheScale = MathS.Pow(MathS.Abs(atZero / leading), Rational.Create(2, denominatorDegree)).InnerSimplified;
            if (Bare((rational.Substitute(x, squareOfTheScale / x) * squareOfTheScale / MathS.Pow(x, 2) - rational).Simplify()) != Integer.Zero)
                return null;
            if (squareOfTheScale == Integer.One)
                return Integer.Zero;
            var ofTheRationalFunction = rational.Integrate(x, Integer.Zero, Real.PositiveInfinity).Simplify();
            if (ofTheRationalFunction.Nodes.Any(node => node is Integralf) || ofTheRationalFunction.Evaled is not Real { IsFinite: true })
                return null;
            return (MathS.Ln(squareOfTheScale) / 2 * ofTheRationalFunction).Simplify();
        }

        private static Entity? LeadingCoefficient(Entity polynomial, Variable x, int degree)
            => LimitSolvers.ParseAsPolynomial(polynomial, x) is { } monomials
               && monomials.FirstOrDefault(monomial => monomial.Key.CompareTo(PeterO.Numbers.EDecimal.FromInt32(degree)) == 0) is { Value: { } coefficient }
                ? coefficient
                : null;

        private static Entity Bare(Entity expr)
        {
            while (expr is Providedf(var inner, _))
                expr = inner;
            return expr;
        }

        private static int? Degree(Entity polynomial, Variable x)
        {
            if (!polynomial.ContainsNode(x))
                return polynomial.Evaled is Complex ? 0 : null;
            if (LimitSolvers.ParseAsPolynomial(polynomial, x) is not { Count: > 0 } monomials
                || monomials.Values.Any(coefficient => coefficient.ContainsNode(x)))
                return null;
            var highest = monomials.Keys.Max()!;
            return highest.IsInteger() && highest.Sign >= 0 && highest.CompareTo(PeterO.Numbers.EDecimal.FromInt32(1000)) < 0
                ? highest.ToInt32Checked() : null;
        }
    }
}
