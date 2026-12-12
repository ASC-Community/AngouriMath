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

namespace AngouriMath.Functions
{
    /// <summary>
    /// Whether two real constants are the same number, proven from how they are written and never from
    /// their decimals. <see langword="false"/> wherever it is not proven, including where they are equal.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Two kinds of constant are read. A <b>product of powers</b> -- rationals, <c>pi</c> and <c>e</c>,
    /// multiplied, divided and raised to rational powers, a power of a negative base only to a whole one --
    /// is written over primes: <c>sqrt(2) sqrt(3)</c> and <c>sqrt(6)</c> are both <c>2^(1/2) 3^(1/2)</c>, and
    /// <c>2 sqrt(2)</c> and <c>sqrt(8)</c> both <c>2^(3/2)</c>. A <b>sum of logarithms</b> -- natural logarithms
    /// of such products of positive value, times rationals and added to rationals -- is written over the
    /// logarithms of primes: <c>ln(2) + ln(3)</c> and <c>ln(6)</c> are both <c>ln 2 + ln 3</c>.
    /// </para>
    /// <para>
    /// Each step is an identity of positive reals, <c>(a b)^r = a^r b^r</c> and <c>ln(a b) = ln a + ln b</c>, so
    /// two constants written alike over the primes are equal. The converse, which would let a difference in
    /// the writing decide that two numbers differ, is not claimed: a factor too large to split is kept whole.
    /// </para>
    /// <para>
    /// For <see cref="PredicateEntailment"/>, where the decimals of two spellings of one number differ in the
    /// last digit. https://github.com/asc-community/AngouriMath/issues/2894
    /// </para>
    /// </remarks>
    internal static class ExactConstantEquality
    {
        /// <summary>Whether <paramref name="left"/> and <paramref name="right"/> are proven to be one number.</summary>
        internal static bool AreEqual(Entity left, Entity right)
        {
            if (left == right)
                return true;
            if (AsAPowerProduct(left) is { } leftProduct && AsAPowerProduct(right) is { } rightProduct
                && leftProduct.Sign == rightProduct.Sign && SameExponents(leftProduct.Exponents, rightProduct.Exponents))
                return true;
            return AsALogarithmicSum(left) is { } leftSum && AsALogarithmicSum(right) is { } rightSum
                && leftSum.Constant.CompareTo(rightSum.Constant) == 0 && SameExponents(leftSum.Coefficients, rightSum.Coefficients);
        }

        /// <summary>
        /// A sign and, by factor, the exponent: <c>sign * product of factor^exponent</c>, every factor a positive
        /// real. Factors are named by the prime they are, by <c>pi</c> or by <c>e</c>.
        /// </summary>
        private sealed class PowerProduct
        {
            internal int Sign;
            internal readonly Dictionary<string, ERational> Exponents = new();
        }

        /// <summary>A rational and, by factor, the coefficient of its logarithm: <c>constant + sum of coefficient * ln(factor)</c>.</summary>
        private sealed class LogarithmicSum
        {
            internal ERational Constant = ERational.Zero;
            internal readonly Dictionary<string, ERational> Coefficients = new();
        }

        private static bool SameExponents(Dictionary<string, ERational> left, Dictionary<string, ERational> right)
        {
            foreach (var pair in left)
                if (!pair.Value.IsZero && (!right.TryGetValue(pair.Key, out var other) || other.CompareTo(pair.Value) != 0))
                    return false;
            foreach (var pair in right)
                if (!pair.Value.IsZero && !left.ContainsKey(pair.Key))
                    return false;
            return true;
        }

        private static void Add(Dictionary<string, ERational> into, string factor, ERational amount)
            => into[factor] = into.TryGetValue(factor, out var already) ? already.Add(amount) : amount;

        /// <summary>The most bits of a numerator or a denominator that is split into primes.</summary>
        private const int MostBitsToSplit = 256;

        /// <summary>The largest trial divisor: a cofactor left after it is kept as one factor.</summary>
        private const int LargestTrialDivisor = 1 << 16;

        /// <summary>
        /// The factors of a positive integer with their multiplicities, primes up to <see cref="LargestTrialDivisor"/>
        /// and whatever is left as one factor; <see langword="null"/> where it is too large to try.
        /// </summary>
        private static List<(string Factor, int Multiplicity)>? Factors(EInteger n)
        {
            if (n.Sign <= 0 || n.GetUnsignedBitLengthAsInt64() > MostBitsToSplit)
                return null;
            var factors = new List<(string, int)>();
            var divisor = EInteger.FromInt32(2);
            for (var d = 2; d <= LargestTrialDivisor && !n.Equals(EInteger.One); d = d == 2 ? 3 : d + 2)
            {
                divisor = EInteger.FromInt32(d);
                if (divisor.Multiply(divisor).CompareTo(n) > 0)
                    break;
                var multiplicity = 0;
                while (n.Remainder(divisor).IsZero)
                {
                    n = n.Divide(divisor);
                    multiplicity++;
                }
                if (multiplicity > 0)
                    factors.Add((d.ToString(System.Globalization.CultureInfo.InvariantCulture), multiplicity));
            }
            if (!n.Equals(EInteger.One))
                factors.Add((n.ToString(), 1));
            return factors;
        }

        /// <summary>A rational written with sums, differences, products, quotients and small whole powers, computed exactly.</summary>
        private static ERational? AsExactRational(Entity expr)
        {
            switch (expr)
            {
                case Rational rational:
                    return rational.ERational;
                case Sumf(var a, var b):
                    return AsExactRational(a) is { } sa && AsExactRational(b) is { } sb ? sa.Add(sb) : null;
                case Minusf(var a, var b):
                    return AsExactRational(a) is { } ma && AsExactRational(b) is { } mb ? ma.Subtract(mb) : null;
                case Mulf(var a, var b):
                    return AsExactRational(a) is { } pa && AsExactRational(b) is { } pb ? pa.Multiply(pb) : null;
                case Divf(var a, var b):
                    return AsExactRational(a) is { } da && AsExactRational(b) is { IsZero: false } db ? da.Divide(db) : null;
                case Powf(var @base, Integer { EInteger: var power }) when power.Abs().CompareTo(EInteger.FromInt32(64)) <= 0:
                    if (AsExactRational(@base) is not { } raised || raised.IsZero && power.Sign <= 0)
                        return null;
                    var result = ERational.One;
                    for (var i = 0; i < power.Abs().ToInt32Checked(); i++)
                        result = result.Multiply(raised);
                    return power.Sign < 0 ? ERational.One.Divide(result) : result;
                default:
                    return null;
            }
        }

        private static PowerProduct? AsAPowerProduct(Entity expr)
        {
            if (AsExactRational(expr) is { } rational)
            {
                var product = new PowerProduct { Sign = rational.Sign };
                if (rational.IsZero)
                    return product;
                if (Factors(rational.Numerator.Abs()) is not { } above || Factors(rational.Denominator) is not { } below)
                    return null;
                foreach (var (factor, multiplicity) in above)
                    Add(product.Exponents, factor, ERational.FromInt32(multiplicity));
                foreach (var (factor, multiplicity) in below)
                    Add(product.Exponents, factor, ERational.FromInt32(-multiplicity));
                return product;
            }
            switch (expr)
            {
                case Constant { Name: "pi" or "e" } constant:
                {
                    var product = new PowerProduct { Sign = 1 };
                    product.Exponents[constant.Name] = ERational.One;
                    return product;
                }
                case Mulf(var a, var b):
                    return Combine(AsAPowerProduct(a), AsAPowerProduct(b), ERational.One);
                case Divf(var a, var b):
                    return AsAPowerProduct(b) is { Sign: not 0 } divisor ? Combine(AsAPowerProduct(a), divisor, ERational.FromInt32(-1)) : null;
                case Powf(var @base, var exponent):
                {
                    if (AsExactRational(exponent) is not { } power || AsAPowerProduct(@base) is not { } inner)
                        return null;
                    var whole = ERational.FromEInteger(power.ToEInteger()).CompareTo(power) == 0;
                    if (inner.Sign == 0)
                        return power.Sign > 0 ? inner : null;
                    // A negative base to a power that is not whole is a choice of branch, not an identity.
                    if (inner.Sign < 0 && !whole)
                        return null;
                    var product = new PowerProduct { Sign = inner.Sign < 0 && !power.ToEInteger().IsEven ? -1 : 1 };
                    foreach (var pair in inner.Exponents)
                        product.Exponents[pair.Key] = pair.Value.Multiply(power);
                    return product;
                }
                default:
                    return null;
            }

            static PowerProduct? Combine(PowerProduct? left, PowerProduct? right, ERational rightPower)
            {
                if (left is null || right is null)
                    return null;
                var product = new PowerProduct { Sign = left.Sign * right.Sign };
                if (product.Sign == 0)
                    return product;
                foreach (var pair in left.Exponents)
                    Add(product.Exponents, pair.Key, pair.Value);
                foreach (var pair in right.Exponents)
                    Add(product.Exponents, pair.Key, pair.Value.Multiply(rightPower));
                return product;
            }
        }

        private static LogarithmicSum? AsALogarithmicSum(Entity expr)
        {
            if (AsExactRational(expr) is { } rational)
                return new LogarithmicSum { Constant = rational };
            switch (expr)
            {
                case Logf(Constant { Name: "e" }, var antilogarithm):
                {
                    if (AsAPowerProduct(antilogarithm) is not { Sign: 1 } product)
                        return null;
                    var sum = new LogarithmicSum();
                    foreach (var pair in product.Exponents)
                        if (pair.Key == "e")
                            sum.Constant = sum.Constant.Add(pair.Value);
                        else
                            Add(sum.Coefficients, pair.Key, pair.Value);
                    return sum;
                }
                case Sumf(var a, var b):
                    return Combine(AsALogarithmicSum(a), AsALogarithmicSum(b), ERational.One);
                case Minusf(var a, var b):
                    return Combine(AsALogarithmicSum(a), AsALogarithmicSum(b), ERational.FromInt32(-1));
                case Mulf(var a, var b):
                    return AsExactRational(a) is { } left ? Scale(AsALogarithmicSum(b), left)
                         : AsExactRational(b) is { } right ? Scale(AsALogarithmicSum(a), right)
                         : null;
                case Divf(var a, var b):
                    return AsExactRational(b) is { IsZero: false } divisor ? Scale(AsALogarithmicSum(a), ERational.One.Divide(divisor)) : null;
                default:
                    return null;
            }

            static LogarithmicSum? Combine(LogarithmicSum? left, LogarithmicSum? right, ERational rightScale)
            {
                if (left is null || right is null)
                    return null;
                var sum = new LogarithmicSum { Constant = left.Constant.Add(right.Constant.Multiply(rightScale)) };
                foreach (var pair in left.Coefficients)
                    Add(sum.Coefficients, pair.Key, pair.Value);
                foreach (var pair in right.Coefficients)
                    Add(sum.Coefficients, pair.Key, pair.Value.Multiply(rightScale));
                return sum;
            }

            static LogarithmicSum? Scale(LogarithmicSum? sum, ERational by)
            {
                if (sum is null)
                    return null;
                var scaled = new LogarithmicSum { Constant = sum.Constant.Multiply(by) };
                foreach (var pair in sum.Coefficients)
                    scaled.Coefficients[pair.Key] = pair.Value.Multiply(by);
                return scaled;
            }
        }
    }
}
