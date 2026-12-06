//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using PeterO.Numbers;

namespace AngouriMath.Functions
{
    /// <summary>Which monomial is the leading one.</summary>
    internal enum MonomialOrder
    {
        /// <summary>
        /// Compare the packed exponents as integers. Free here, because the packing puts the
        /// first variable in the most significant byte, and a lexicographic basis is
        /// triangular — but it is also what makes coefficients explode, so it is the order
        /// to answer in rather than the order to compute in.
        /// </summary>
        Lexicographic,

        /// <summary>
        /// Total degree first, then the last variable the two differ in, where the smaller
        /// exponent wins. Has to be computed rather than compared, and is worth it: on dense
        /// input it finishes systems lexicographic cannot, with coefficients smaller by two
        /// orders of magnitude.
        /// </summary>
        DegreeReverseLexicographic,
    }

    internal sealed partial class MultivariatePolynomial
    {
        internal ERational CoefficientOf(Monomial monomial)
            => terms.TryGetValue(monomial, out var value) ? value : ERational.Zero;

        internal IEnumerable<Monomial> Monomials => terms.Keys;

        /// <summary>The coefficient of the monomial with every exponent zero.</summary>
        internal ERational ConstantCoefficient => CoefficientOf(Functions.Monomial.One);

        internal static MultivariatePolynomial Term(int variableCount, Monomial monomial, ERational coefficient)
        {
            var built = new Dictionary<Monomial, ERational>();
            if (!coefficient.IsZero)
                built[monomial] = coefficient.InLowestTerms();
            return new(variableCount, built);
        }

        /// <summary>The greatest monomial under <paramref name="order"/>; zero if there is none.</summary>
        internal Monomial LeadingMonomial(MonomialOrder order)
        {
            var found = false;
            var best = Functions.Monomial.One;
            foreach (var monomial in terms.Keys)
                if (!found || Greater(order, monomial, best))
                {
                    best = monomial;
                    found = true;
                }
            return best;
        }

        internal ERational LeadingCoefficient(MonomialOrder order) => terms[LeadingMonomial(order)];

        internal static bool Greater(MonomialOrder order, Monomial left, Monomial right)
        {
            if (order is MonomialOrder.Lexicographic)
                return left > right;
            int leftDegree = left.TotalDegree, rightDegree = right.TotalDegree;
            if (leftDegree != rightDegree)
                return leftDegree > rightDegree;
            return left.ReverseLexicographicallyAfter(right);
        }

        internal static int PowerOfMonomial(Monomial monomial, int variable) => PowerOf(monomial, variable);

        internal static Monomial PackMonomial(int variable, int power) => Pack(variable, power);

        internal static int TotalDegree(Monomial monomial) => monomial.TotalDegree;

        internal static bool MonomialDivides(Monomial divisor, Monomial dividend) => divisor.Divides(dividend);

        /// <summary>Only valid where <see cref="MonomialDivides"/> holds.</summary>
        internal static Monomial MonomialQuotient(Monomial dividend, Monomial divisor) => dividend - divisor;

        internal static Monomial MonomialLcm(Monomial left, Monomial right) => Functions.Monomial.Lcm(left, right);

        /// <summary>
        /// Reaches the private multiplication by a single term, which already refuses rather
        /// than wraps when an exponent would outgrow its byte.
        /// </summary>
        internal MultivariatePolynomial? TimesTerm(Monomial monomial, ERational coefficient)
            => MultiplyByTerm(monomial, coefficient);

        internal static bool TryTimesMonomials(Monomial left, Monomial right, int variableCount, out Monomial product)
            => TryMultiplyMonomials(left, right, variableCount, out product);

        internal MultivariatePolynomial MakeMonic(MonomialOrder order)
            => IsZero ? this : ScaleBy(ERational.One.Divide(LeadingCoefficient(order)));

        /// <summary>Decimal digits in the widest numerator or denominator carried here.</summary>
        internal int MaxCoefficientDigits()
        {
            var widest = 0;
            foreach (var coefficient in terms.Values)
            {
                var numerator = coefficient.Numerator.Abs().ToString().Length;
                if (numerator > widest) widest = numerator;
                var denominator = coefficient.Denominator.Abs().ToString().Length;
                if (denominator > widest) widest = denominator;
            }
            return widest;
        }
    }
}
