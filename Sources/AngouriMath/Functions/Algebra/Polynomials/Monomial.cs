//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;

namespace AngouriMath.Functions
{
    /// <summary>
    /// The exponent vector of a monomial of <see cref="MultivariatePolynomial"/>, packed a byte
    /// to a variable into two words: the first eight variables in <c>high</c>, the next eight in
    /// <c>low</c>, the first of each in its most significant byte.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Comparing two of these word by word is the lexicographic order on exponents, which is
    /// what <see cref="MultivariatePolynomial.DivideExact(MultivariatePolynomial, int)"/> needs
    /// and what the Gröbner solver's lexicographic order is.
    /// </para>
    /// <para>
    /// Two words rather than one so that a rational function in nine variables has a
    /// canonical form. One word held eight, and a ninth was refused, so the canonical form had
    /// no answer for an expression with nine names in it and <c>Simplify</c> fell back on rules
    /// whose reach depends on how the names sort.
    /// https://github.com/asc-community/AngouriMath/issues/2721
    /// A polynomial in eight variables or fewer leaves <c>low</c> zero, and then hashes and
    /// compares as its one word did.
    /// </para>
    /// </remarks>
    internal readonly struct Monomial : IEquatable<Monomial>, IComparable<Monomial>
    {
        /// <summary>A byte each in two words.</summary>
        internal const int Capacity = 16;

        private const int PerWord = 8;
        private const int BitsPerVariable = 8;
        private const ulong PowerMask = 0xFF;

        private readonly ulong high;
        private readonly ulong low;

        private Monomial(ulong high, ulong low)
        {
            this.high = high;
            this.low = low;
        }

        /// <summary>Every exponent zero: the monomial of a constant.</summary>
        internal static Monomial One => default;

        internal bool IsOne => (high | low) == 0;

        private static int ShiftOf(int variable) => (PerWord - 1 - variable % PerWord) * BitsPerVariable;

        /// <summary><paramref name="variable"/> to <paramref name="power"/>, which has to fit in a byte.</summary>
        internal static Monomial Of(int variable, int power)
        {
            var packed = (ulong)power << ShiftOf(variable);
            return variable < PerWord ? new(packed, 0) : new(0, packed);
        }

        internal int PowerOf(int variable)
            => (int)(((variable < PerWord ? high : low) >> ShiftOf(variable)) & PowerMask);

        /// <summary>The same monomial with <paramref name="variable"/> to the power zero.</summary>
        internal Monomial Without(int variable)
        {
            var mask = ~(PowerMask << ShiftOf(variable));
            return variable < PerWord ? new(high & mask, low) : new(high, low & mask);
        }

        /// <summary>The union of two monomials sharing no variable.</summary>
        public static Monomial operator |(Monomial left, Monomial right)
            => new(left.high | right.high, left.low | right.low);

        /// <summary>
        /// The product, exponent by exponent. Exact where no exponent of the sum passes a
        /// byte, which <see cref="TryMultiply"/> checks and this does not.
        /// </summary>
        public static Monomial operator +(Monomial left, Monomial right)
            => new(left.high + right.high, left.low + right.low);

        /// <summary>
        /// The quotient, exponent by exponent. Exact where <paramref name="right"/> divides
        /// <paramref name="left"/>, which <see cref="Divides"/> checks and this does not.
        /// </summary>
        public static Monomial operator -(Monomial left, Monomial right)
            => new(left.high - right.high, left.low - right.low);

        // Every exponent is at most MultivariatePolynomial.MaxDegree, 127, so the top bit of
        // each byte is clear. That bit is what lets a whole word of exponents be added,
        // compared or tested at once: a byte cannot carry into its neighbour.
        private const ulong TopBits = 0x8080808080808080UL;
        private const ulong BelowTopBits = 0x7F7F7F7F7F7F7F7FUL;
        private const ulong EvenBytes = 0x00FF00FF00FF00FFUL;

        /// <summary>
        /// The product, or <see langword="false"/> where an exponent of it would pass
        /// <see cref="MultivariatePolynomial.MaxDegree"/>: where the top bit of its byte is set.
        /// </summary>
        internal static bool TryMultiply(Monomial left, Monomial right, out Monomial product)
        {
            product = left + right;
            return ((product.high | product.low) & TopBits) == 0;
        }

        /// <summary>Whether every exponent of this is at most the same exponent of <paramref name="multiple"/>.</summary>
        internal bool Divides(Monomial multiple)
            => (((multiple.high | TopBits) - high) & TopBits) == TopBits
            && (((multiple.low | TopBits) - low) & TopBits) == TopBits;

        /// <summary>Whether no variable occurs in both.</summary>
        internal static bool Coprime(Monomial left, Monomial right)
            => (Occurring(left.high) & Occurring(right.high)) == 0
            && (Occurring(left.low) & Occurring(right.low)) == 0;

        /// <summary>The top bit of each byte that is not zero.</summary>
        private static ulong Occurring(ulong word) => (word + BelowTopBits) & TopBits;

        /// <summary>The least common multiple: the larger exponent of each variable.</summary>
        internal static Monomial Lcm(Monomial left, Monomial right)
            => new(Larger(left.high, right.high), Larger(left.low, right.low));

        private static ulong Larger(ulong left, ulong right)
        {
            // The top bit of each byte where the left one is at least the right one, then
            // that bit spread over its byte.
            var leftWins = (((left | TopBits) - right) & TopBits) >> 7;
            var mask = leftWins * 0xFF;
            return (left & mask) | (right & ~mask);
        }

        /// <summary>The sum of the exponents.</summary>
        internal int TotalDegree => SumOfBytes(high) + SumOfBytes(low);

        private static int SumOfBytes(ulong word)
        {
            // Pairs of bytes into four sixteen-bit lanes, each at most 254, whose sum, at
            // most 1016, the multiplication gathers into the top lane.
            var pairs = (word & EvenBytes) + ((word >> 8) & EvenBytes);
            return (int)((pairs * 0x0001000100010001UL) >> 48);
        }

        /// <summary>
        /// Of two monomials of the same total degree, whether this one comes later in the
        /// degree reverse lexicographic order: in the last variable where they differ, its
        /// exponent is the smaller.
        /// </summary>
        internal bool ReverseLexicographicallyAfter(Monomial other)
            => low != other.low ? LastByteSmaller(low, other.low) : LastByteSmaller(high, other.high);

        private static bool LastByteSmaller(ulong here, ulong there)
        {
            for (var shift = 0; shift < 64; shift += BitsPerVariable)
            {
                ulong mine = (here >> shift) & PowerMask, theirs = (there >> shift) & PowerMask;
                if (mine != theirs)
                    return mine < theirs;
            }
            return false;
        }

        public int CompareTo(Monomial other)
        {
            var byHigh = high.CompareTo(other.high);
            return byHigh != 0 ? byHigh : low.CompareTo(other.low);
        }

        public static bool operator >(Monomial left, Monomial right) => left.CompareTo(right) > 0;

        public static bool operator <(Monomial left, Monomial right) => left.CompareTo(right) < 0;

        public bool Equals(Monomial other) => high == other.high && low == other.low;

        public override bool Equals(object? obj) => obj is Monomial other && Equals(other);

        public static bool operator ==(Monomial left, Monomial right) => left.Equals(right);

        public static bool operator !=(Monomial left, Monomial right) => !left.Equals(right);

        public override int GetHashCode() => (high ^ (low * 0x9E3779B97F4A7C15UL)).GetHashCode();

        public override string ToString() => $"{high:X16}{low:X16}";
    }
}
