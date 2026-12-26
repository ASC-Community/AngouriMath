//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using System.Numerics;
using System.Collections.Concurrent;
using System.Collections.Generic;
using AngouriMath.Core.Exceptions;
using PeterO.Numbers;
using AngouriMath.Extensions;

// The kernel algebra in Functions/Algebra/Polynomials is internal and is reached from the
// public surface only through Simplify, Solve and Integrate, which means a test driven from
// outside cannot separate a defect in a greatest common divisor from a defect in whichever
// caller happened to invoke it. The pieces that carry their own mathematics -- Berlekamp over
// a prime field, the Hensel lift, the subresultant sequence -- are checked against exhaustive
// or independently computed answers of their own, and that needs them to be nameable there.
// The key is this assembly's own, so the test project signs with key.snk too; the alternative
// to naming it is dropping the strong name, which is a published property of the package.
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("UnitTests, PublicKey="
    + "0024000004800000940000000602000000240000525341310004000001000100f54ef0f5905ba32e"
    + "cae04751103c5565283a4c4fa2b07627ff7a7e556b287f198203a09935d998ce9d812a696aa2e71c"
    + "552aeb08b7a67f49a5557ef4faab3d9f033182be1a646b24c932399732107462848dcb97acecc844"
    + "9997b1b77e6bd337e1116878226dd4954e004f11193ccd8e29fc156615c798f733712923ffe8d6c5")]

// And to the benchmark project, for one question that cannot be asked from outside: whether a
// rule expressed as data costs more than the same rule as an arm of a `switch`. #746 v2.0 names a
// slower Simplify as unacceptable, so the migration in #248 is only viable if that cost is
// measured rather than assumed, and the matching engine is internal.
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("DotnetBenchmark, PublicKey="
    + "0024000004800000940000000602000000240000525341310004000001000100f54ef0f5905ba32e"
    + "cae04751103c5565283a4c4fa2b07627ff7a7e556b287f198203a09935d998ce9d812a696aa2e71c"
    + "552aeb08b7a67f49a5557ef4faab3d9f033182be1a646b24c932399732107462848dcb97acecc844"
    + "9997b1b77e6bd337e1116878226dd4954e004f11193ccd8e29fc156615c798f733712923ffe8d6c5")]

// And to the MCP server behind `amcli mcp`, whose tools answer from the catalogue of operations in
// Core/Operations, which stays internal until v3. The server is no package of its own: it ships
// inside the terminal's tool with the library it was built against, so it never meets another
// version's internals. https://github.com/asc-community/AngouriMath/issues/1684
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("AngouriMath.Mcp, PublicKey="
    + "0024000004800000940000000602000000240000525341310004000001000100f54ef0f5905ba32e"
    + "cae04751103c5565283a4c4fa2b07627ff7a7e556b287f198203a09935d998ce9d812a696aa2e71c"
    + "552aeb08b7a67f49a5557ef4faab3d9f033182be1a646b24c932399732107462848dcb97acecc844"
    + "9997b1b77e6bd337e1116878226dd4954e004f11193ccd8e29fc156615c798f733712923ffe8d6c5")]

namespace AngouriMath
{
    // Visibility for the class is internal so we can use public for methods as we like
    /// <summary>
    /// This is a set of extensions for internal use. You might be more interested
    /// in publicly exposed <see cref="AngouriMathExtensions"/> or function class <see cref="MathS"/>
    /// </summary>
    internal static class InternalAMExtensions
    {
        private static Exception AngouriBugException(string v)
        {
            throw new NotImplementedException();
        }

        public static TOut AggregateIndexed<TIn, TOut>(this TIn[] arr, TOut seed, Func<TOut, int, TIn, TOut> func)
            => Enumerable.Range(1, arr.Length - 1).Select(id => (id, arr[id])).Aggregate(func(seed, 0, arr[0]), (acc, pair) => func(acc, pair.Item1, pair.Item2));

        /// <summary>
        /// Concatenates 2-element tuples into an IEnumerable
        /// { (1, 2), (3, 4), (5, 6) } -> { 1, 2, 3, 4, 5, 6 }
        /// </summary>
        public static IEnumerable<T> ConcatTuples<T>(this IEnumerable<(T, T)> arrOfTuplesToConcat)
        {
            var l = new List<T>();
            foreach (var el in arrOfTuplesToConcat)
            {
                l.Add(el.Item1);
                l.Add(el.Item2);
            }
            return l;
        }

        /// <summary>
        /// Checks that if the sequences point to the same object or that all elements of them point to the same objects
        /// </summary>
        public static bool SequencesAreEqualReferences<T>(this (IEnumerable<T>, IEnumerable<T>) seqs)
        {
            if (ReferenceEquals(seqs.Item1, seqs.Item2))
                return true;
            if (seqs.Item1.Count() != seqs.Item2.Count())
                return false;
            foreach (var (left, right) in seqs.Zip())
                if (!ReferenceEquals(left, right))
                    return false;
            return true;
        }

        internal record struct Zipped<T1, T2, TList1, TList2>(TList1 First, TList2 Second)
            where TList1 : IReadOnlyList<T1>
            where TList2 : IReadOnlyList<T2>
        {
            public ZippedEnumerator<T1, T2, TList1, TList2> GetEnumerator()
                => new(First, Second);
        }

        internal struct ZippedEnumerator<T1, T2, TList1, TList2>
            where TList1 : IReadOnlyList<T1>
            where TList2 : IReadOnlyList<T2>
        {
            private readonly TList1 list1;
            private readonly TList2 list2;
            private readonly int list1Length;
            private readonly int list2Length;
            private int curr;

            public ZippedEnumerator(TList1 list1, TList2 list2)
            {
                this.list1 = list1;
                this.list2 = list2;
                list1Length = list1.Count;
                list2Length = list2.Count;
                curr = -1;
            }

            public (T1, T2) Current
                => (list1[curr], list2[curr]);

            public bool MoveNext()
            {
                curr++;
                if (curr == list1Length && curr == list2Length)
                    return false;
                if (curr < list1Length && curr < list2Length)
                    return true;
                throw new AngouriBugException(
                    $"Collections should have the same size, and these are {list1Length} and {list2Length}");
            }
        }

        public static Zipped<T1, T2, TList1, TList2> ZipLists<T1, T2, TList1, TList2>(this (TList1, TList2) seqs)
            where TList1 : IReadOnlyList<T1>
            where TList2 : IReadOnlyList<T2>
            => new(seqs.Item1, seqs.Item2);

        public static IEnumerable<(T1 left, T2 right)> Zip<T1, T2>(this (IEnumerable<T1>, IEnumerable<T2>) seqs)
        {
            var iterLeft = seqs.Item1.GetEnumerator();
            var iterRight = seqs.Item2.GetEnumerator();
            bool leftAdv, rightAdv;
            while ((leftAdv = iterLeft.MoveNext()) & (rightAdv = iterRight.MoveNext()))
                yield return (iterLeft.Current, iterRight.Current);

            if (leftAdv != rightAdv)
                throw new AngouriBugException(
                    $"Collections should have the same size, and the {(leftAdv ? "right" : "left")} one ran out first");
        }

        public static IEnumerable<(T1 left, T2 right)> EachForEach<T1, T2>(this (IEnumerable<T1>, IEnumerable<T2>) seqs)
        {
            foreach (var a in seqs.Item1)
                foreach (var b in seqs.Item2)
                    yield return (a, b);
        }

        public static IEnumerable<TResult> EachForEach<T1, T2, TResult>(this (IEnumerable<T1>, IEnumerable<T2>) seqs, Func<T1, T2, TResult> op)
        {
            foreach (var a in seqs.Item1)
                foreach (var b in seqs.Item2)
                    yield return op(a, b);
        }


        public static IEnumerable<T> IntersectSequences<T>(this (IEnumerable<T>, IEnumerable<T>) seqs)
        {
            var tempSet = new HashSet<T>();
            tempSet.Clear();
            foreach (var s in seqs.Item1)
                tempSet.Add(s);
            foreach (var s in seqs.Item2)
                if (tempSet.Contains(s))
                    yield return s;
        }

        /// <summary>
        /// <c>z / |z|</c>, and the sign of a real number, so that it is <c>1</c> at <c>+oo</c> and <c>-1</c> at <c>-oo</c>, as
        /// evaluation has it, where <c>z / |z|</c> was <c>∞ / ∞</c>, <c>NaN</c>. https://github.com/asc-community/AngouriMath/issues/2247
        /// </summary>
        public static System.Numerics.Complex Signum(this System.Numerics.Complex z)
            => z == 0 ? 0
            : z.Imaginary == 0 ? z.Real switch { > 0 => 1, < 0 => -1, _ => double.NaN }
            : z / z.Magnitude;

        public static System.Numerics.Complex Abs(this System.Numerics.Complex z)
            => System.Numerics.Complex.Abs(z);

        public sealed class ConstantCache
        {
            public static ConstantCache Lookup(EContext context)
            {
                if (!Constants.TryGetValue(context, out var cache))
                    lock (Constants)
                        if (!Constants.TryGetValue(context, out cache))
                        {
                            cache = new ConstantCache(context);
                            Constants.Add(context, cache);
                        }
                return cache;
            }
            private static Dictionary<EContext, ConstantCache> Constants => constants ??= new();
            [ThreadStatic] private static Dictionary<EContext, ConstantCache>? constants;
            ConstantCache(EContext context)
            {
                Half = EDecimal.One.Divide(2, context);
                Pi = EDecimal.PI(context);
                TwoPi = Pi.Multiply(2, context);
                HalfPi = Pi.Multiply(Half, context);
                QuarterPi = HalfPi.Multiply(Half, context);
                E = EDecimal.One.Exp(context);
                // The fixed point the logarithm's and the exponential's series run in: the
                // context's digits in bits, and forty-eight bits over for the series' own
                // truncations and the exponential's ten squarings.
                FixedBits = (int)(context.Precision.ToInt32Checked() * 3.32192809488736 + 48);
                FixedOne = BigInteger.One << FixedBits;
                FixedSqrt2 = ToFixed(EDecimal.FromString("1.41421356237309504880168872420969807856967187537694"), FixedBits);
                FixedPi = ToFixed(Pi, FixedBits);
                FixedTwoPi = FixedPi << 1;
                FixedHalfPi = FixedPi >> 1;
                // ln 2 = 2 artanh(1/3), and ln 10 = ln 8 + ln 5/4 = 3 ln 2 + 2 artanh(1/9).
                FixedLn2 = TwiceArtanh(FixedOne / 3, FixedBits);
                FixedLn10 = FixedLn2 * 3 + TwiceArtanh(FixedOne / 9, FixedBits);
            }
            /// <summary>Represents <see cref="Math.PI"/></summary>
            public EDecimal Pi { get; }
            /// <summary>The bits after the point of the fixed-point numbers below</summary>
            public int FixedBits { get; }
            /// <summary>One, in fixed point: 2 to the <see cref="FixedBits"/></summary>
            public BigInteger FixedOne { get; }
            /// <summary>
            /// 10 to <paramref name="power"/>, kept once each: a fixed-point number is read
            /// back as a decimal by one of a few powers near the context's digits.
            /// </summary>
            public BigInteger TenTo(int power)
            {
                if (!powersOfTen.TryGetValue(power, out var result))
                    powersOfTen[power] = result = BigInteger.Pow(BigTen, power);
                return result;
            }
            private readonly Dictionary<int, BigInteger> powersOfTen = new();
            /// <summary>
            /// <c>ln(1 + j/64)</c> in fixed point, for <paramref name="sixtyFourths"/> = j
            /// from -19 to 27, which covers <c>[1/sqrt 2, sqrt 2]</c>: the logarithm's
            /// argument is divided by the nearest of these before its series, so that the
            /// series' argument is within 1/256. Built outward from <c>ln 1 = 0</c> when first
            /// asked, one short series a step -- <c>ln((64 + j)/(63 + j)) = 2 artanh(1/(127 + 2j))</c>
            /// above one and <c>ln((64 - k)/(65 - k)) = -2 artanh(1/(129 - 2k))</c> below it.
            /// </summary>
            public BigInteger FixedLnOfOnePlus(int sixtyFourths)
            {
                if (sixtyFourths >= 0)
                {
                    while (lnAbove.Count <= sixtyFourths)
                        lnAbove.Add(lnAbove[lnAbove.Count - 1] + TwiceArtanh(FixedOne / (127 + 2 * lnAbove.Count), FixedBits));
                    return lnAbove[sixtyFourths];
                }
                while (lnBelow.Count <= -sixtyFourths)
                    lnBelow.Add(lnBelow[lnBelow.Count - 1] - TwiceArtanh(FixedOne / (129 - 2 * lnBelow.Count), FixedBits));
                return lnBelow[-sixtyFourths];
            }
            private readonly List<BigInteger> lnAbove = new() { BigInteger.Zero };
            private readonly List<BigInteger> lnBelow = new() { BigInteger.Zero };
            /// <summary>
            /// <c>arctan(j/64)</c> in fixed point for <paramref name="sixtyFourths"/> = j from
            /// 0 to 64: the arctangent's argument is brought within 1/128 of zero by the
            /// nearest of these, <c>arctan x = arctan c + arctan((x - c)/(1 + xc))</c>. Built
            /// up from <c>arctan 0 = 0</c> when first asked, one short series a step:
            /// <c>arctan(j/64) - arctan((j - 1)/64) = arctan(64/(4096 + j(j - 1)))</c>.
            /// </summary>
            public BigInteger FixedArctanOf(int sixtyFourths)
            {
                while (arctans.Count <= sixtyFourths)
                {
                    var j = arctans.Count;
                    arctans.Add(arctans[j - 1] + ArctanSeries((FixedOne << 6) / (4096 + j * (j - 1)), FixedBits));
                }
                return arctans[sixtyFourths];
            }
            private readonly List<BigInteger> arctans = new() { BigInteger.Zero };
            /// <summary>The square root of 2, in fixed point, to fifty digits</summary>
            public BigInteger FixedSqrt2 { get; }
            /// <summary>Pi in fixed point, to the context's digits</summary>
            public BigInteger FixedPi { get; }
            /// <summary>2 pi in fixed point</summary>
            public BigInteger FixedTwoPi { get; }
            /// <summary>Pi / 2 in fixed point</summary>
            public BigInteger FixedHalfPi { get; }
            /// <summary>The natural logarithm of 2, in fixed point</summary>
            public BigInteger FixedLn2 { get; }
            /// <summary>The natural logarithm of 10, in fixed point</summary>
            public BigInteger FixedLn10 { get; }
            /// <summary>Represents 2 * <see cref="Math.PI"/></summary>
            public EDecimal TwoPi { get; }
            /// <summary>Represents <see cref="Math.PI"/> / 2</summary>
            public EDecimal HalfPi { get; }
            /// <summary>Represents <see cref="Math.PI"/> / 4</summary>
            public EDecimal QuarterPi { get; }
            /// <summary>Represents <see cref="Math.E"/></summary>
            public EDecimal E { get; }
            /// <summary>Represents 0.5</summary>
            public EDecimal Half { get; }
        }

        /// <summary>
        /// <a href="https://en.wikipedia.org/wiki/Least_common_multiple#Using_the_greatest_common_divisor"/>
        /// </summary>
        public static EInteger Lcm(this EInteger bigintFirst, EInteger bigintSecond) =>
            bigintFirst.IsZero && bigintSecond.IsZero
            ? EInteger.Zero
            : bigintFirst.Abs().Divide(bigintFirst.GreatestCommonDivisor(bigintSecond)).Multiply(bigintSecond.Abs());

        /// <summary><a href="https://en.wikipedia.org/wiki/Combination"/>, equivalent to nCr
        /// or <a href="https://en.wikipedia.org/wiki/Binomial_coefficient"/></summary>
        public static EInteger Combinations(this EInteger n, EInteger k) =>
            n.Factorial() / ((n - k).Factorial() * k.Factorial());

        /// <summary>
        /// Euler's totient of <paramref name="n"/>, 0 for an <paramref name="n"/> that is not positive, or
        /// <see langword="null"/> where <paramref name="n"/> cannot be factorised (<see cref="TryFactorize"/>).
        /// <a href="https://en.wikipedia.org/wiki/Euler%27s_totient_function"/>
        /// </summary>
        internal static EInteger? TryPhi(this EInteger n)
        {
            if (n.Sign <= 0)
                return EInteger.Zero;
            if (n.TryFactorize() is not { } factors)
                return null;
            var result = EInteger.One;
            foreach (var (prime, power) in factors)
                result *= prime.Pow(power - 1) * (prime - 1);
            return result;
        }

        /// <summary>
        /// Computes Euler phi function
        /// <a href="https://en.wikipedia.org/wiki/Euler%27s_totient_function"/>
        /// </summary>
        /// If integer x is non-positive, the result will be 0
        public static EInteger Phi(this EInteger n)
            => n.TryPhi() ?? throw Unfactorised(n);

        /// <summary>
        /// Factorization of integer
        /// </summary>
        public static IEnumerable<(EInteger prime, EInteger power)> Factorize(this EInteger n)
            => n.TryFactorize() ?? throw Unfactorised(n);

        private static NotSufficientlySupportedException Unfactorised(EInteger n)
            => new($"{n} has a factor that is neither proven prime nor split, and is not factorised");

        /// <summary>How far trial division goes before the rest is asked whether it is prime.</summary>
        private const int TrialDivisionLimit = 1 << 16;

        /// <summary>How many steps Pollard's rho takes, for each of its constants, before it gives up on a split.</summary>
        private const int RhoSteps = 1 << 18;

        /// <summary>
        /// The prime factorisation of <paramref name="n"/>, the primes in increasing order, empty for an
        /// <paramref name="n"/> below 2, or <see langword="null"/> where a factor is neither proven prime nor split.
        /// </summary>
        /// <remarks>
        /// This was trial division over <c>long</c>, and for every <paramref name="n"/> past 2^63 it threw
        /// <c>OverflowException</c>, though the first division finds a factor like 2 or 7 at any size: <c>phi(7^30)</c>
        /// threw from <c>Simplify</c>. Its loop ran while the square of the divisor was at most the running totient,
        /// not what was left to factor, so <c>2^62</c> took 1.5e9 divisions after the first had divided every 2 out;
        /// and past 3037000499 that square wrapped negative, so the largest prime below 2^63 never finished. Now trial
        /// division in <see cref="EInteger"/> to <see cref="TrialDivisionLimit"/>, bounded by what is left, then
        /// <see cref="Primes.IsPrime"/>, Miller–Rabin and Lucas–Lehmer, for the rest, and Pollard's rho to split a
        /// rest that is composite. https://github.com/asc-community/AngouriMath/issues/2342
        /// </remarks>
        internal static List<(EInteger Prime, EInteger Power)>? TryFactorize(this EInteger n)
        {
            var byPrime = new SortedDictionary<EInteger, EInteger>();
            if (n.CompareTo(EInteger.FromInt32(2)) < 0)
                return new();
            var rest = n;
            void Add(EInteger prime, EInteger power)
                => byPrime[prime] = (byPrime.TryGetValue(prime, out var already) ? already : EInteger.Zero) + power;
            for (var divisor = 2; divisor <= TrialDivisionLimit; divisor += divisor == 2 ? 1 : 2)
            {
                var asInteger = EInteger.FromInt32(divisor);
                if (asInteger * asInteger > rest)
                    break;
                var power = EInteger.Zero;
                while (rest.Remainder(asInteger).IsZero)
                {
                    rest /= asInteger;
                    power += 1;
                }
                if (!power.IsZero)
                    Add(asInteger, power);
            }
            var pending = new Stack<EInteger>();
            if (!rest.Equals(EInteger.One))
                pending.Push(rest);
            while (pending.Count > 0)
            {
                Core.Multithreading.MultithreadingFunctional.ExitIfCancelled();
                var factor = pending.Pop();
                // Past the trial division a factor whose square is past it has no divisor it did not try.
                var limit = EInteger.FromInt32(TrialDivisionLimit);
                var isPrime = factor.CompareTo(limit * limit) <= 0 ? true : Primes.IsPrime(factor);
                if (isPrime is true)
                {
                    Add(factor, EInteger.One);
                    continue;
                }
                if (isPrime is null || PollardRho(factor) is not { } split)
                    return null;
                pending.Push(split);
                pending.Push(factor / split);
            }
            var factors = new List<(EInteger, EInteger)>(byPrime.Count);
            foreach (var pair in byPrime)
                factors.Add((pair.Key, pair.Value));
            return factors;
        }

        /// <summary>A proper divisor of the odd composite <paramref name="n"/>, or <see langword="null"/>.</summary>
        private static EInteger? PollardRho(EInteger n)
        {
            for (var constant = 1; constant <= 4; constant++)
            {
                var c = EInteger.FromInt32(constant);
                EInteger Step(EInteger x) => (x * x + c).Remainder(n);
                var (slow, fast, divisor) = (EInteger.FromInt32(2), EInteger.FromInt32(2), EInteger.One);
                for (var step = 0; step < RhoSteps && divisor.Equals(EInteger.One); step++)
                {
                    slow = Step(slow);
                    fast = Step(Step(fast));
                    divisor = (slow - fast).Abs().Gcd(n);
                }
                if (!divisor.Equals(EInteger.One) && !divisor.Equals(n))
                    return divisor;
            }
            return null;
        }

        /// <summary>
        /// The number of divisors of <paramref name="n"/>, 0 for an <paramref name="n"/> that is not positive, or
        /// <see langword="null"/> where it cannot be factorised.
        /// </summary>
        internal static EInteger? TryCountDivisors(this EInteger n)
        {
            if (n.Sign <= 0)
                return EInteger.Zero;
            if (n.TryFactorize() is not { } factors)
                return null;
            var result = EInteger.One;
            foreach (var (_, power) in factors)
                result *= power + 1;
            return result;
        }

        /// <summary>
        /// Count of all divisors of an integer
        /// </summary>
        /// If integer x is non-positive, the result will be 0
        public static EInteger CountDivisors(this EInteger n)
            => n.TryCountDivisors() ?? throw Unfactorised(n);

        public static bool GreaterThan(this EDecimal bigDecimalOne, EDecimal bigDecimalTwo) =>
            bigDecimalOne.CompareTo(bigDecimalTwo) > 0;
        public static bool GreaterThanOrEquals(this EDecimal bigDecimalOne, EDecimal bigDecimalTwo) =>
            bigDecimalOne.CompareTo(bigDecimalTwo) >= 0;
        public static bool LessThan(this EDecimal bigDecimalOne, EDecimal bigDecimalTwo) =>
            bigDecimalOne.CompareTo(bigDecimalTwo) < 0;
        public static bool LessThanOrEquals(this EDecimal bigDecimalOne, EDecimal bigDecimalTwo) =>
            bigDecimalOne.CompareTo(bigDecimalTwo) <= 0;

        /// <summary>Analogy of <see cref="Math.Cos(double)"/></summary>
        public static EDecimal Cos(this EDecimal x, EContext context)
            => x.IsFinite ? SinAndCos(x, context).Cos : EDecimal.NaN;

        /// <summary>
        /// <paramref name="context"/> with <paramref name="digits"/> more of precision, the same
        /// instance every time for the same context: <see cref="ConstantCache"/> is keyed by the
        /// context instance, so a working context built afresh on every call would have pi
        /// recomputed on every call, and would leave an entry behind each time.
        /// </summary>
        internal static EContext WithGuardDigits(EContext context, int digits)
        {
            var table = digits switch
            {
                5 => fiveMoreDigits,
                8 => eightMoreDigits,
                12 => twelveMoreDigits,
                _ => throw new AngouriBugException("A guard-digit count without its table"),
            };
            return table.GetValue(context, c => c.WithPrecision(c.Precision.ToInt32Checked() + digits));
        }
        [ConstantField] private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<EContext, EContext> eightMoreDigits = new();
        [ConstantField] private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<EContext, EContext> fiveMoreDigits = new();
        [ConstantField] private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<EContext, EContext> twelveMoreDigits = new();

        /// <summary>
        /// <paramref name="context"/> at <paramref name="digits"/> rounded up to a multiple of sixteen, one
        /// instance for each: the constants are cached by the context, and a new one computed them again.
        /// </summary>
        internal static EContext Wider(EContext context, int digits)
            => widerContexts.GetOrAdd((context, (digits + 15) / 16 * 16),
                static key => key.Context.WithBigPrecision(EInteger.FromInt32(key.Digits)));
        [ConcurrentField] private static readonly System.Collections.Concurrent.ConcurrentDictionary<(EContext Context, int Digits), EContext> widerContexts = new();

        /// <summary>
        /// <paramref name="context"/> with no bound on the exponent, one per context instance for the
        /// reason <see cref="WithGuardDigits"/> gives: for a quotient whose terms leave the caller's
        /// range when the quotient does not.
        /// </summary>
        internal static EContext WithUnboundedExponents(EContext context)
            => unboundedExponents.GetValue(context, static c => c.WithUnlimitedExponents());
        [ConstantField] private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<EContext, EContext> unboundedExponents = new();

        /// <summary>
        /// <paramref name="context"/> with the exponent range of the default settings, one per context instance for the reason
        /// <see cref="WithGuardDigits"/> gives, and <paramref name="context"/> itself where it has that range.
        /// </summary>
        internal static EContext WithTheDefaultExponents(EContext context)
            => context.HasExponentRange && context.EMin.CompareTo(-DefaultExponent) == 0 && context.EMax.CompareTo(DefaultExponent) == 0
                ? context : defaultExponents.GetValue(context, static c => c.WithExponentRange(-DefaultExponent, DefaultExponent));
        private const int DefaultExponent = 100000;
        [ConstantField] private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<EContext, EContext> defaultExponents = new();

        /// <summary>
        /// The sine and the cosine of <paramref name="x"/> together, each to the precision of
        /// <paramref name="context"/>: the argument reduced to <c>[-pi, pi]</c> and then halved
        /// until it is below a twentieth, two Taylor series of a dozen terms there, and the
        /// double-angle formulas back up.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The series alone, on an argument up to <c>pi</c>, is sixty terms at a hundred digits
        /// and its cost was most of a <c>sin(x)</c>; halved six times the argument is below a
        /// twentieth and fifteen terms are enough, and a doubling is a multiplication. Each
        /// doubling multiplies the absolute error by about four, so the work is done with
        /// eight digits more than asked for and rounded at the end.
        /// </para>
        /// <para>
        /// The sine is its own series and not <c>sqrt(1 - cos^2)</c>, which it was: that loses
        /// half the digits wherever the sine is small, and <c>sin(10^-10)</c> came back to fifty
        /// digits at a hundred. https://github.com/asc-community/AngouriMath/issues/1338
        /// </para>
        /// </remarks>
        internal static (EDecimal Sin, EDecimal Cos) SinAndCos(EDecimal x, EContext context)
        {
            // A decimal argument is known to the context's digits, so its error is |x| 10^(-precision),
            // and reduced by 2 pi that is what is left: from 10^(precision - 16) on, fewer than sixteen
            // digits of the sine are right, and past 10^precision none are. cos(exp(300)), 1.9e130,
            // was 0.23 where it is -0.98. It has no value to give, and is NaN; an exact argument is
            // written out to the digits it needs and reduced by SinAndCosOfAnExactArgument.
            // https://github.com/asc-community/AngouriMath/issues/2668
            if (x.CompareToTotalMagnitude(tenToTheEight) >= 0
                && x.Exponent.Add(x.Precision()).CompareTo(context.Precision.Subtract(DigitsAReductionKeeps)) > 0)
                return (EDecimal.NaN, EDecimal.NaN);
            return SinAndCosOfAnExactArgument(x, context);
        }

        /// <summary>The fewest digits a reduction by <c>2 pi</c> is let to leave a sine or a cosine of a decimal.</summary>
        private const int DigitsAReductionKeeps = 16;

        /// <summary>
        /// <see cref="SinAndCos"/> of an <paramref name="x"/> that is exactly the number it is written as, at
        /// whatever magnitude: an exact rational written out to the digits its reduction needs.
        /// </summary>
        internal static (EDecimal Sin, EDecimal Cos) SinAndCosOfAnExactArgument(EDecimal x, EContext context)
        {
            // Reduced below by a multiple of 2 pi in pi's working digits, whose error the multiple
            // scales: from 10^8 on that is more than the guard digits, and sin(10^500) had none of
            // its digits right. So the reduction is done first with pi to as many more digits as
            // the argument has before its point. https://github.com/asc-community/AngouriMath/issues/2668
            if (x.CompareToTotalMagnitude(tenToTheEight) >= 0)
                return SinAndCosOfAnExactArgument(ReducedByTwoPi(x, context.Precision.ToInt32Checked() + x.Exponent.Add(x.Precision()).ToInt32Checked()), context);
            var working = WithGuardDigits(context, 8);
            if (x.CompareToTotalMagnitude(belowEightGuardDigits) < 0)
            {
                // Fixed point carries the eight guard digits as absolute precision, so below
                // 10^-8 a sine would come back short of the context's digits, and at 10^-200 as
                // 0. The two series in floating point instead, a handful of terms each.
                // https://github.com/asc-community/AngouriMath/issues/2668
                var xSquared = x.Multiply(x, working);
                var smallSin = x;
                var smallCos = EDecimal.One;
                var sinPower = x;
                var cosPower = EDecimal.One;
                for (var k = 1; k < 100000; k++)
                {
                    cosPower = cosPower.Multiply(xSquared, working).Divide(-(2 * k - 1) * (2 * k), working);
                    sinPower = sinPower.Multiply(xSquared, working).Divide(-(2 * k) * (2 * k + 1), working);
                    var nextSin = smallSin.Add(sinPower, working);
                    var nextCos = smallCos.Add(cosPower, working);
                    // Compared as numbers: a zero's terms are zeros of ever smaller exponents, which
                    // differ from each other as representations.
                    if (nextSin.CompareTo(smallSin) == 0 && nextCos.CompareTo(smallCos) == 0)
                        break;
                    smallSin = nextSin;
                    smallCos = nextCos;
                }
                return (smallSin.RoundToPrecision(context), smallCos.RoundToPrecision(context));
            }
            var consts = ConstantCache.Lookup(working);
            var bits = consts.FixedBits;
            var one = consts.FixedOne;

            // In fixed point from here: the reduction is integer arithmetic on pi's digits,
            // and a halving is a shift.
            var fixedX = ToFixed(x, bits);
            // Into [-pi, pi]: the nearest multiple of 2 pi off.
            var shifted = fixedX + consts.FixedPi;
            var turns = BigInteger.DivRem(shifted, consts.FixedTwoPi, out var rest);
            if (shifted.Sign < 0 && !rest.IsZero)
                turns -= 1;   // the division truncates, and this floors
            if (!turns.IsZero)
                fixedX -= consts.FixedTwoPi * turns;
            // Into [-pi/2, pi/2], with the sign the fold costs the cosine.
            var negateCos = false;
            if (fixedX > consts.FixedHalfPi)
            {
                // sin(x) = sin(pi - x), cos(x) = -cos(pi - x)
                fixedX = consts.FixedPi - fixedX;
                negateCos = true;
            }
            else if (fixedX < -consts.FixedHalfPi)
            {
                // sin(x) = sin(-pi - x), cos(x) = -cos(-pi - x)
                fixedX = -consts.FixedPi - fixedX;
                negateCos = true;
            }

            // Halve until |x| < 1/20.
            var halvings = 0;
            var twentieth = one / 20;
            while (BigInteger.Abs(fixedX) > twentieth)
            {
                fixedX = HalveFixed(fixedX);
                halvings++;
            }

            var square = MultiplyFixed(fixedX, fixedX, bits);
            // sin: x - x^3/3! + ...; and the cosine is sqrt(1 - sin^2), which at |x| < 1/20
            // is within 1/800 of one and cancels nothing -- the other way round, the sine
            // from the cosine, is what lost half the digits (see the remarks).
            var sinTerm = fixedX;
            var sin = fixedX;
            for (var i = 1; i < 100000; i++)
            {
                sinTerm = -MultiplyFixed(sinTerm, square, bits) / ((2 * i) * (2 * i + 1));
                if (sinTerm.IsZero)
                    break;
                sin += sinTerm;
            }
            var cos = IntegerSquareRoot((one - MultiplyFixed(sin, sin, bits)) << bits);
            for (var i = 0; i < halvings; i++)
            {
                // sin(2y) = 2 sin(y) cos(y), cos(2y) = 2 cos(y)^2 - 1
                var doubledSin = MultiplyFixed(sin, cos, bits) << 1;
                cos = (MultiplyFixed(cos, cos, bits) << 1) - one;
                sin = doubledSin;
            }
            if (negateCos)
                cos = -cos;
            return (FromFixed(sin, consts, working).RoundToPrecision(context), FromFixed(cos, consts, working).RoundToPrecision(context));
        }

        /// <summary>
        /// <paramref name="x"/> less the multiple of <c>2 pi</c> nearest it, to about
        /// <paramref name="digits"/> less the digits <paramref name="x"/> has before its point, which
        /// is <c>2 pi</c>'s error times the multiple. <c>2 pi</c> is made once for each 256 digits a
        /// thread asks for: a thousand digits of it take milliseconds, and twenty thousand a second.
        /// </summary>
        private static EDecimal ReducedByTwoPi(EDecimal x, int digits)
        {
            var bucket = (digits + 32 + 255) / 256 * 256;
            var held = twoPiByDigits ??= new();
            if (!held.TryGetValue(bucket, out var entry))
            {
                var wide = EContext.ForPrecision(bucket).WithUnlimitedExponents();
                entry = (wide, EDecimal.PI(wide).Multiply(2, wide));
                held[bucket] = entry;
            }
            // Not RemainderNear, which is NaN for a quotient of five hundred digits.
            var turns = x.Divide(entry.TwoPi, entry.Context).RoundToExponent(0, ERounding.HalfEven);
            return x.Subtract(turns.Multiply(entry.TwoPi, entry.Context), entry.Context);
        }
        [ThreadStatic] private static Dictionary<int, (EContext Context, EDecimal TwoPi)>? twoPiByDigits;

        /// <summary>Analogy of <see cref="Math.Tan(double)"/></summary>
        public static EDecimal Tan(this EDecimal x, EContext context)
        {
            if (!x.IsFinite) return EDecimal.NaN;
            var (sin, cos) = SinAndCos(x, context);
            if (cos.IsZero) return EDecimal.NaN;
            return sin.Divide(cos, context);
        }
        /// <summary>Analogy of <see cref="Math.Sin(double)"/></summary>
        public static EDecimal Sin(this EDecimal x, EContext context)
            => x.IsFinite ? SinAndCos(x, context).Sin : EDecimal.NaN;

        public static EDecimal Signum(this EDecimal x, EContext _)
            => x.Sign;

        /// <summary>
        /// 1 / Cos(x)
        /// </summary>
        public static EDecimal Secant(this EDecimal x, EContext context)
        {
            if (!x.IsFinite)
                return EDecimal.NaN;
            return EDecimal.One.Divide(x.Cos(context), context);
        }

        /// <summary>
        /// 1 / Sin(x)
        /// </summary>
        public static EDecimal Cosecant(this EDecimal x, EContext context)
        {
            if (!x.IsFinite)
                return EDecimal.NaN;
            return EDecimal.One.Divide(x.Sin(context), context);
        }

        /// <summary>
        /// sec(x) = value
        /// 1 / cos(x) = value
        /// 1 / value = cos(x)
        /// x = arccos(1 / value)
        /// </summary>
        public static EDecimal Arcsecant(this EDecimal x, EContext context)
        {
            if (!x.IsFinite)
                return EDecimal.NaN;
            return EDecimal.One.Divide(x.Acos(context), context);
        }

        /// <summary>
        /// csc(x) = value
        /// 1 / sin(x) = value
        /// 1 / value = sin(x)
        /// x = arcsin(1 / value)
        /// </summary>
        public static EDecimal Arccosecant(this EDecimal x, EContext context)
        {
            if (!x.IsFinite)
                return EDecimal.NaN;
            return EDecimal.One.Divide(x.Arcsin(context), context);
        }

        /// <summary>Analogy of <see cref="Math.Asin(double)"/></summary>
        /// <remarks>
        /// <c>arcsin(x) = arctan(x/sqrt(1 - x^2))</c>, with <c>1 - x^2</c> as <c>(1 - x)(1 + x)</c>
        /// so that nothing cancels near the ends: <c>1 - x</c> is exact for an <c>x</c> of the
        /// context's width. The series it was, in <c>x</c> directly, converges like
        /// <c>x^(2n)/n^(3/2)</c> and took a hundred terms at a hundred digits for an
        /// argument of a third.
        /// </remarks>
        public static EDecimal Arcsin(this EDecimal x, EContext context)
        {
            if (x.GreaterThan(EDecimal.One) || x.LessThan(-EDecimal.One))
                return EDecimal.NaN;
            var consts = ConstantCache.Lookup(context);

            //known values
            if (x.IsZero) return x;
            if (x.Equals(EDecimal.One)) return consts.HalfPi;
            if (x.Equals(-EDecimal.One)) return -consts.HalfPi;
            // No tolerance about 1: arcsin(1 - 10^(-20)) is pi/2 - 1.4e-10, and was pi/2 because 10^(-20) is below
            // PrecisionErrorZeroRange. https://github.com/asc-community/AngouriMath/issues/1944
            //asin function is odd function
            if (x.IsNegative) return -Arcsin(-x, context);

            var working = WithGuardDigits(context, 5);
            var oneMinusSquare = EDecimal.One.Subtract(x, working).Multiply(EDecimal.One.Add(x, working), working);
            return Arctan(x.Divide(oneMinusSquare.SqrtByIntegerRoot(working), working), working).RoundToPrecision(context);
        }

        /// <summary>Analogy of <see cref="Math.Atan(double)"/></summary>
        /// <remarks>
        /// Reduced to <c>[0, 1]</c> by <c>arctan(x) = pi/2 - arctan(1/x)</c>, then to within
        /// 1/128 of zero by the nearest <c>c = j/64</c> -- <c>arctan x = arctan c +
        /// arctan((x - c)/(1 + xc))</c>, with <c>arctan c</c> from the constant cache -- where
        /// the series <c>y - y^3/3 + y^5/5 - ...</c> is thirty terms at a hundred digits, each
        /// a multiplication and a division by a small integer. It was halved to a twentieth
        /// by <c>arctan(x) = 2 arctan(x/(1 + sqrt(1 + x^2)))</c>, three square roots and
        /// forty-seven terms; before that the arcsine of <c>x/sqrt(1 + x^2)</c>, two
        /// milliseconds at a hundred digits for an argument of a third.
        /// https://github.com/asc-community/AngouriMath/issues/1338
        /// </remarks>
        public static EDecimal Arctan(this EDecimal x, EContext context)
        {
            if (x.IsNaN()) return EDecimal.NaN;
            var consts = ConstantCache.Lookup(context);
            if (x.IsInfinity()) return x.Sign * consts.HalfPi;
            if (x.IsZero) return x;
            if (x.Equals(EDecimal.One)) return consts.QuarterPi;
            if (x.IsNegative) return -Arctan(-x, context);
            var working = WithGuardDigits(context, 5);
            if (x.GreaterThan(EDecimal.One))
                return ConstantCache.Lookup(working).HalfPi.Subtract(Arctan(EDecimal.One.Divide(x, working), working), working).RoundToPrecision(context);
            if (x.CompareTo(belowFiveGuardDigits) < 0)
            {
                // Below 10^-5 the fixed point's absolute precision, five guard digits, would
                // leave the arctangent short of the context's digits, and at 10^-200 it was 0;
                // so the series in floating point, a handful of terms.
                // https://github.com/asc-community/AngouriMath/issues/2668
                var xSquared = x.Multiply(x, working);
                var power = x;
                var smallSum = x;
                for (var k = 1; k < 100000; k++)
                {
                    power = power.Multiply(xSquared, working).Negate();
                    var next = smallSum.Add(power.Divide(2 * k + 1, working), working);
                    if (next.CompareTo(smallSum) == 0)
                        break;
                    smallSum = next;
                }
                return smallSum.RoundToPrecision(context);
            }

            // In fixed point from here. The nearest sixty-fourth is exact in fixed point
            // (FixedBits is at least six), so the table's entry is the arctangent of it.
            var workingConsts = ConstantCache.Lookup(working);
            var bits = workingConsts.FixedBits;
            var one = workingConsts.FixedOne;
            var fixedX = ToFixed(x, bits);
            var j = (int)(((fixedX << 6) + (one >> 1)) >> bits);
            var c = (one >> 6) * j;
            var y = ((fixedX - c) << bits) / (one + MultiplyFixed(fixedX, c, bits));
            var sum = ArctanSeries(y, bits) + workingConsts.FixedArctanOf(j);
            return FromFixed(sum, workingConsts, working).RoundToPrecision(context);
        }

        /// <summary>
        /// <c>y - y^3/3 + y^5/5 - ...</c> in fixed point, which is <c>arctan y</c>; for
        /// <c>|y|</c> within 1/128, thirty terms at a hundred digits.
        /// </summary>
        private static BigInteger ArctanSeries(BigInteger y, int bits)
        {
            var square = MultiplyFixed(y, y, bits);
            var power = y;
            var sum = y;
            for (var i = 1; i < 100000; i++)
            {
                power = -MultiplyFixed(power, square, bits);
                var term = power / (2 * i + 1);
                if (term.IsZero)
                    break;
                sum += term;
            }
            return sum;
        }
        /// <summary>Analogy of <see cref="Math.Acos(double)"/></summary>
        /// <remarks>
        /// <c>pi/2 - arcsin(x)</c> up to a half, and <c>arctan(sqrt((1 - x)(1 + x))/x)</c> past it, where the difference
        /// would cancel: <c>arccos(1 - 10^(-20))</c> is 1.4e-10, and was 0.
        /// https://github.com/asc-community/AngouriMath/issues/1944
        /// </remarks>
        public static EDecimal Acos(this EDecimal x, EContext context)
        {
            var consts = ConstantCache.Lookup(context);
            if (x.IsZero) return consts.HalfPi;
            if (x.Equals(EDecimal.One)) return EDecimal.Zero;
            if (x.GreaterThan(EDecimal.One) || x.LessThan(-EDecimal.One)) return EDecimal.NaN;
            if (x.IsNegative) return consts.Pi.Subtract(Acos(-x, context), context);
            if (x.CompareTo(EDecimal.FromString("0.5")) <= 0)
                return consts.HalfPi.Subtract(Arcsin(x, context), context);
            var working = WithGuardDigits(context, 5);
            var oneMinusSquare = EDecimal.One.Subtract(x, working).Multiply(EDecimal.One.Add(x, working), working);
            return Arctan(oneMinusSquare.SqrtByIntegerRoot(working).Divide(x, working), working).RoundToPrecision(context);
        }

        /// <summary>
        /// Analogy of <see cref="Math.Atan2(double, double)"/> for more see this
        /// <img src="http://i.imgur.com/TRLjs8R.png"/>
        /// </summary>
        /// <remarks>
        /// <b>A zero is a zero, whatever its sign.</b> <c>Math.Atan2</c> reads a negative zero
        /// as a limit from below and answers <c>-pi</c> on the negative axis for it, and this
        /// did the same. A decimal's negative zero is not a limit: it is what
        /// <c>0E-100 * -0.43</c> multiplies to, an artefact of the exponent arithmetic, and
        /// reading <c>-pi</c> off it put <c>-1.54 - 0i</c> a hair below the negative axis, so
        /// that <c>(-1.54)^(-1/2)</c> came back <c>+0.80 i</c> with the downcasting off and
        /// <c>-0.80 i</c> with it on -- the setting deciding a branch. A number on the negative
        /// axis has argument <c>pi</c>. <c>EDecimal.Sign</c> is 0 for either zero, and is what
        /// is read here. https://github.com/asc-community/AngouriMath/issues/1378
        /// </remarks>
        public static EDecimal Arctan2(this EDecimal y, EDecimal x, EContext context)
        {
            if (y.IsNaN() || x.IsNaN()) return EDecimal.NaN;
            var consts = ConstantCache.Lookup(context);
            const int inf = 100;

            // Values for infinity: https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Global_Objects/Math/atan2
            return (x.Sign * (x.IsInfinity() ? inf : 1), y.Sign * (y.IsInfinity() ? inf : 1)) switch
            {
                (inf, inf) => consts.QuarterPi,
                (inf, -inf) => -consts.QuarterPi,
                (-inf, inf) => consts.QuarterPi * 3,
                (-inf, -inf) => -consts.QuarterPi * 3,
                (_, inf) => consts.HalfPi,
                (_, -inf) => -consts.HalfPi,
                (-inf, -1) => -consts.Pi,
                (-inf, 0) => consts.Pi,
                (-inf, 1) => consts.Pi,
                (inf, _) => EDecimal.Zero,
                (1, _) => Arctan(y.Divide(x, context), context),
                (-1, -1) => Arctan(y.Divide(x, context), context).Subtract(consts.Pi, context),
                (-1, 0) => consts.Pi,
                (-1, 1) => Arctan(y.Divide(x, context), context).Add(consts.Pi, context),
                (0, 1) => consts.HalfPi,
                (0, -1) => -consts.HalfPi,
                // The origin: pi for a negative zero on the x axis, as Math.Atan2 has it, and
                // zero otherwise -- the sign of y decides nothing, see above.
                (0, 0) => x.IsNegative ? consts.Pi : EDecimal.Zero,
                _ => throw new AngouriBugException("Unexpected scenario"),
            };
        }


        // The logarithm and the exponential are series, and a series in EDecimal pays for
        // each term an alignment of exponents, an exact sum and a rounding -- two to three
        // microseconds a term at a hundred digits, which is why PeterO's Log and Exp are
        // three hundred to seven hundred microseconds. The series here run in fixed point:
        // an integer holding the value times 2^FixedBits, where a product is a big-integer
        // multiply and a shift, a division by a term's index an integer division, and a sum
        // an addition -- a tenth of a microsecond a term -- and the value is a decimal again
        // by scaling to a power of ten a few digits past the precision and rounding.
        // https://github.com/asc-community/AngouriMath/issues/1338

        // The fixed-point integers are System.Numerics.BigInteger, not EInteger: a multiply
        // of two hundred-digit integers is 109 ns there and 1,271 ns in PeterO's, a division
        // 193 against 953, and the series are made of those -- sin(0.37) at a hundred digits
        // was 44 µs on EInteger where mpmath, on CPython's integers, which are as fast as the
        // BCL's, is 5.7. The decimal is converted once on the way in and once on the way out,
        // as two's-complement bytes, which both types read and write.
        // https://github.com/asc-community/AngouriMath/issues/1338

        /// <summary>The integer as the BCL's, by its two's-complement bytes.</summary>
        private static BigInteger ToBig(EInteger n) => new(n.ToBytes(littleEndian: true));

        /// <summary>The integer as PeterO's, by its two's-complement bytes.</summary>
        private static EInteger ToEInteger(BigInteger n) => EInteger.FromBytes(n.ToByteArray(), littleEndian: true);

        [ConstantField] private static readonly BigInteger BigTen = new(10);

        /// <summary><paramref name="x"/> times 2^<paramref name="bits"/>, truncated to an integer.</summary>
        private static BigInteger ToFixed(EDecimal x, int bits)
        {
            var exponent = x.Exponent.ToInt32Checked();
            var mantissa = ToBig(x.Mantissa);
            return exponent >= 0
                ? (mantissa * BigInteger.Pow(BigTen, exponent)) << bits
                : (mantissa << bits) / BigInteger.Pow(BigTen, -exponent);
        }

        /// <summary>
        /// A fixed-point <paramref name="n"/> as a decimal to <paramref name="working"/>'s
        /// digits. The scaling to a power of ten is done in <see cref="BigInteger"/>, with
        /// six digits over the precision, and only the rounding is left to
        /// <see cref="EDecimal"/>: the exact reading, <c>n 5^bits</c> over
        /// <c>10^bits</c>, costs a multiply and a rounding of four times the digits.
        /// https://github.com/asc-community/AngouriMath/issues/1338
        /// </summary>
        private static EDecimal FromFixed(BigInteger n, ConstantCache consts, EContext working)
        {
            var bits = consts.FixedBits;
            // The value is n / 2^bits, so its leading digit is near 10^(log10(2) (bitlen n - bits)).
            // The byte length overestimates the bit length by up to seven, which only asks for
            // up to two digits more than the six.
            var magnitude = (int)Math.Floor((n.ToByteArray().Length * 8 - bits) * 0.30102999566398120);
            var digits = working.Precision.ToInt32Checked() + 6 - magnitude;
            var mantissa = digits >= 0
                ? (n * consts.TenTo(digits)) >> bits
                : (n >> bits) / consts.TenTo(-digits);
            return EDecimal.Create(ToEInteger(mantissa), -digits).RoundToPrecision(working);
        }

        /// <summary>
        /// The product of two fixed-point numbers, truncated towards zero -- a shift alone
        /// floors, and a negative term of a series floored never reaches zero.
        /// </summary>
        private static BigInteger MultiplyFixed(BigInteger a, BigInteger b, int bits)
        {
            var product = a * b;
            return product.Sign < 0 ? -((-product) >> bits) : product >> bits;
        }

        /// <summary>Half of a fixed-point number, truncated towards zero.</summary>
        private static BigInteger HalveFixed(BigInteger a)
            => a.Sign < 0 ? -((-a) >> 1) : a >> 1;

        /// <summary>
        /// The integer square root, floored. The root of the top half of the bits, shifted
        /// back, is right to a quarter of them; one Newton step from a value on either side
        /// lands at or above the root (<c>(r + n/r)/2 &gt;= sqrt(n)</c>) with the error
        /// squared, the next one squares it again, and the iteration then descends to the
        /// floor and stops -- three divisions at the full width and three at a quarter of it,
        /// where a power of two above the root took one division per bit of the exponent.
        /// </summary>
        private static BigInteger IntegerSquareRoot(BigInteger n)
        {
            if (n.Sign <= 0)
                return BigInteger.Zero;
            // The byte count is a bound on the bit length that netstandard2.0's BigInteger
            // can give without a logarithm.
            var bytes = n.ToByteArray().Length;
            BigInteger root;
            if (bytes <= 8)
            {
                // Fits a double's exponent; its square root is within one of the floor.
                root = new BigInteger(Math.Sqrt((double)n));
                while (root * root > n)
                    root -= 1;
                while ((root + 1) * (root + 1) <= n)
                    root += 1;
                return root;
            }
            // A multiple of sixteen, so that its half is a whole number of bits.
            var shift = (bytes / 2) * 8;
            root = IntegerSquareRoot(n >> shift) << (shift / 2);
            root = (root + n / root) >> 1;
            while (true)
            {
                var next = (root + n / root) >> 1;
                if (next >= root)
                    return root;
                root = next;
            }
        }

        /// <summary>
        /// The square root of a nonnegative finite <paramref name="x"/> to
        /// <paramref name="context"/>, correctly rounded in its rounding mode, as PeterO's
        /// <see cref="EDecimal.Sqrt(EContext)"/> is: the mantissa, made a whole number of
        /// twice the digits and more by an even power of ten, has its integer square root
        /// taken -- exactly floored, so the true root lies within one unit above it -- and a
        /// sticky digit appended, 1 where the root was inexact, so that the rounding to the
        /// context decides every tie as the true root would. PeterO's is Newton's iteration
        /// in decimal; this is the integer one, faster by the same factor as the series above
        /// it are. Zero, a negative, an infinity and NaN are PeterO's answers.
        /// https://github.com/asc-community/AngouriMath/issues/1338
        /// </summary>
        /// <remarks>
        /// The exponent is kept as an <see cref="EInteger"/>, as <see cref="EDecimal"/> keeps it: under a
        /// context with no bound on it a square is past <c>10^(2^31)</c> long before its digits are many, and
        /// the modulus of <c>(-10^20 + 3/10 + i/5)!</c>'s reflected denominator, about <c>10^(2 10^21)</c>,
        /// threw an <see cref="OverflowException"/> where the factorial is 0 in the caller's range.
        /// https://github.com/asc-community/AngouriMath/issues/2878
        /// </remarks>
        public static EDecimal SqrtByIntegerRoot(this EDecimal x, EContext context)
        {
            if (!x.IsFinite || x.IsNegative || x.IsZero)
                return x.Sqrt(context);
            var exponent = x.Exponent;
            var mantissa = ToBig(x.Mantissa);
            var digits = x.Precision().ToInt32Checked();
            if (!exponent.IsEven)
            {
                // sqrt(m 10^e) = sqrt(10 m) 10^((e - 1)/2): the power taken out must be even.
                mantissa *= BigTen;
                exponent = exponent.Subtract(EInteger.One);
                digits += 1;
            }
            // Padded so that the root has two digits past the context's precision, for the
            // rounding to read, and then one more for the sticky digit.
            var precision = context.Precision.ToInt32Checked();
            var padding = Math.Max(0, (2 * (precision + 2) - digits + 1) / 2);
            if (padding > 0)
                mantissa *= BigInteger.Pow(BigTen, 2 * padding);
            var root = IntegerSquareRoot(mantissa);
            var sticky = root * root == mantissa ? BigInteger.Zero : BigInteger.One;
            return EDecimal.Create(ToEInteger(root * BigTen + sticky), exponent.Divide(2).Subtract(padding + 1)).RoundToPrecision(context);
        }

        /// <summary>
        /// <c>2 artanh(y)</c> as its series <c>2 (y + y^3/3 + y^5/5 + ...)</c>, which is
        /// <c>ln((1 + y)/(1 - y))</c>, in fixed point: twenty-five terms at a hundred digits
        /// for <c>|y|</c> within <c>1/256</c>, which the logarithm's reduction reaches, and a
        /// hundred and thirty for the third that gives <c>ln 2</c>.
        /// </summary>
        private static BigInteger TwiceArtanh(BigInteger y, int bits)
        {
            var square = MultiplyFixed(y, y, bits);
            var term = y;
            var sum = y;
            for (var k = 1; k < 100000; k++)
            {
                term = MultiplyFixed(term, square, bits);
                if (term.IsZero)
                    break;
                sum += term / (2 * k + 1);
            }
            return sum << 1;
        }

        [ConstantField] private static readonly EDecimal tenToTheEight = EDecimal.FromString("1E+8");
        [ConstantField] private static readonly EDecimal belowEightGuardDigits = EDecimal.FromString("1E-8");
        [ConstantField] private static readonly EDecimal belowFiveGuardDigits = EDecimal.FromString("1E-5");
        [ConstantField] private static readonly EDecimal sqrt2 = EDecimal.FromString("1.4142135623730950488");
        [ConstantField] private static readonly EDecimal halfSqrt2 = EDecimal.FromString("0.70710678118654752440");

        /// <summary>
        /// The natural logarithm of <paramref name="x"/> to the precision of
        /// <paramref name="context"/>: the argument written as a mantissa times a power of ten
        /// and of two, the mantissa brought between <c>1/sqrt(2)</c> and <c>sqrt(2)</c>, and
        /// the mantissa divided by the nearest <c>t = 1 + j/64</c>, whose logarithm the
        /// constant cache holds, and <c>2 artanh((q - 1)/(q + 1))</c> for the quotient, a
        /// series in a square below <c>1/65536</c> -- twenty-five terms at a hundred digits
        /// where the series straight from <c>[1/sqrt(2), sqrt(2)]</c> was eighty -- in fixed
        /// point. PeterO's <see cref="EDecimal.Log(EContext)"/> is seven hundred microseconds
        /// at a hundred digits; this is under ten. An argument within
        /// <c>[1/sqrt(2), sqrt(2)]</c> goes to the reduction as it is, and one within 1/128 of
        /// 1 to the series as it is, so a value near 1 keeps every digit rather than losing
        /// them to <c>ln 10 - 3 ln 2 - ...</c> cancelling. Zero, a negative, an infinity and
        /// NaN are PeterO's answers.
        /// https://github.com/asc-community/AngouriMath/issues/1338
        /// </summary>
        /// <remarks>
        /// The power of ten is an integer of any size, as <see cref="EDecimal"/> keeps it: under a context with no bound on
        /// the exponent <c>(e^e^27)^(3/2)</c> is about <c>10^(3.5 10^11)</c>, and its logarithm threw an
        /// <see cref="OverflowException"/> where it is <c>3/2 e^27</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3214
        /// </remarks>
        public static EDecimal NaturalLogarithm(this EDecimal x, EContext context)
        {
            if (!x.IsFinite || x.IsNegative || x.IsZero)
                return x.Log(context);
            var working = WithGuardDigits(context, 8);
            var consts = ConstantCache.Lookup(working);
            var bits = consts.FixedBits;
            BigInteger mantissa;
            var tens = EInteger.Zero;
            var twos = 0;
            if (x.CompareTo(sqrt2) <= 0 && x.CompareTo(halfSqrt2) >= 0)
                mantissa = ToFixed(x, bits);
            else
            {
                // m * 10^tens with 1 <= m < 10, by moving the point: the digits are untouched;
                // then halved, exactly, until it is at most sqrt(2).
                tens = x.Exponent.Add(x.Precision()).Subtract(1);
                mantissa = ToFixed(x.MovePointLeft(tens), bits);
                while (mantissa > consts.FixedSqrt2)
                {
                    mantissa >>= 1;
                    twos++;
                }
            }
            // The nearest 1 + j/64, exact in fixed point (FixedBits is at least six), and the
            // mantissa over it, within 1/128 of one.
            var one = consts.FixedOne;
            var j = (int)((((mantissa - one) << 6) + (one >> 1)) >> bits);
            if (j != 0)
                mantissa = (mantissa << bits) / (one + (one >> 6) * j);
            var y = ((mantissa - one) << bits) / (mantissa + one);
            var log = TwiceArtanh(y, bits);
            if (j != 0)
                log += consts.FixedLnOfOnePlus(j);
            if (twos != 0)
                log += consts.FixedLn2 * twos;
            if (!tens.IsZero)
                log += consts.FixedLn10 * ToBig(tens);
            return FromFixed(log, consts, working).RoundToPrecision(context);
        }

        /// <summary>
        /// <c>e</c> to the <paramref name="x"/> to the precision of <paramref name="context"/>:
        /// <c>x = k ln 2 + r</c> with <c>|r|</c> at most half of <c>ln 2</c>, <c>r</c> halved
        /// ten times, the Taylor series there -- twenty-five terms at a hundred digits -- and
        /// ten squarings and the power of two back, in fixed point. PeterO's
        /// <see cref="EDecimal.Exp(EContext)"/> is three hundred microseconds at a hundred
        /// digits; this is about ten. An argument beyond a thousand in magnitude, and an
        /// infinity or NaN, are PeterO's answers.
        /// https://github.com/asc-community/AngouriMath/issues/1338
        /// </summary>
        public static EDecimal Exponential(this EDecimal x, EContext context)
        {
            if (!x.IsFinite || x.Abs().CompareTo(EDecimal.FromInt32(1000)) > 0)
                return PastTheExponents(x, context) ?? x.Exp(context);
            if (x.IsZero)
                return EDecimal.One;
            // Twelve guard digits: the ten squarings each double the error, three digits,
            // and the reduction by up to fifteen hundred times ln 2 costs four.
            var working = WithGuardDigits(context, 12);
            var consts = ConstantCache.Lookup(working);
            var bits = consts.FixedBits;
            var fixedX = ToFixed(x, bits);
            var k = BigInteger.DivRem(fixedX, consts.FixedLn2, out var r);
            var halfLn2 = consts.FixedLn2 >> 1;
            if (r > halfLn2)
            {
                k += 1;
                r -= consts.FixedLn2;
            }
            else if (r < -halfLn2)
            {
                k -= 1;
                r += consts.FixedLn2;
            }
            const int halvings = 10;
            r = r.Sign < 0 ? -((-r) >> halvings) : r >> halvings;
            var term = consts.FixedOne;
            var sum = consts.FixedOne;
            for (var n = 1; n < 100000; n++)
            {
                term = MultiplyFixed(term, r, bits) / n;
                if (term.IsZero)
                    break;
                sum += term;
            }
            for (var i = 0; i < halvings; i++)
                sum = MultiplyFixed(sum, sum, bits);
            var power = (int)k;
            if (power >= 0)
                return FromFixed(sum << power, consts, working).RoundToPrecision(context);
            return FromFixed(sum, consts, working)
                .Divide(EDecimal.FromEInteger(EInteger.One.ShiftLeft(-power)), working)
                .RoundToPrecision(context);
        }

        /// <summary>
        /// <c>+oo</c> or 0 where <c>e^x</c> is past <paramref name="context"/>'s exponents, decided from
        /// <c>x</c> against <c>ln 10</c> times the largest and the least exponent, and null where it is
        /// not. PeterO's exponential works its way to the overflow through a power of <c>e</c> as large
        /// as the argument: <c>sinh(exp(10000))</c>, whose argument is 8.8e4342, took 38 seconds to be
        /// <c>+oo</c> once the exponents reached a hundred thousand.
        /// https://github.com/asc-community/AngouriMath/issues/2668
        /// </summary>
        internal static EDecimal? PastTheExponents(EDecimal x, EContext context)
        {
            if (!x.IsFinite || !context.HasExponentRange)
                return null;
            // Two exponents beyond each end, and the subnormals' digits below the least, so that
            // nothing within the range is decided here.
            var over = EDecimal.FromEInteger(context.EMax.Add(2)).Multiply(lnTenAbove);
            // The size of the value, x / ln 10 decimal digits, is recorded with it, so that what is made of it can be
            // read at that size. https://github.com/asc-community/AngouriMath/issues/2851
            if (x.CompareTo(over) > 0)
            {
                Entity.Number.Real.NoteASize(x.ToDouble() / lnTen);
                return EDecimal.PositiveInfinity;
            }
            var under = EDecimal.FromEInteger(context.EMin.Negate().Add(context.Precision).Add(2)).Multiply(lnTenAbove).Negate();
            // The zero an underflow leaves, at the least exponent and not at 0, so that a value made of it is known
            // to have been flushed. https://github.com/asc-community/AngouriMath/issues/2851
            if (x.CompareTo(under) < 0)
            {
                Entity.Number.Real.NoteASize(x.ToDouble() / lnTen);
                return EDecimal.Create(EInteger.Zero, context.EMin.Subtract(context.Precision).Add(EInteger.One));
            }
            return null;
        }
        /// <summary>
        /// Whether <paramref name="x"/> is finite and past <c>10^1000</c> either way. Without a bound on the exponents the
        /// power of <c>e</c> to it, whose power of ten has as many digits as <paramref name="x"/> has before its point,
        /// is worked out in full: 0.7 s at <c>10^1000</c>, 3.5 s at <c>10^2000</c> and more than 30 s at <c>10^5000</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3214
        /// </summary>
        internal static bool IsPastTheReachOfAnExponential(this EDecimal x)
            => x.IsFinite && x.CompareToTotalMagnitude(reachOfAnExponential) > 0;
        [ConstantField] private static readonly EDecimal reachOfAnExponential = EDecimal.FromString("1E+1000");
        [ConstantField] private static readonly EDecimal lnTenAbove = EDecimal.FromString("2.3026");
        private const double lnTen = 2.302585092994046;

        /// <summary>Analogy of <see cref="Math.Sinh(double)"/></summary>
        public static EDecimal Sinh(this EDecimal x, EContext context)
        {
            var y = x.Exponential(context);
            var yy = EDecimal.One.Divide(y, context);
            return y.Subtract(yy, context).Divide(2, context);
        }

        /// <summary>Analogy of <see cref="Math.Cosh(double)"/></summary>
        public static EDecimal Cosh(this EDecimal x, EContext context)
        {
            var y = x.Exponential(context);
            var yy = EDecimal.One.Divide(y, context);
            return y.Add(yy, context).Divide(2, context);
        }

        /// <summary>Analogy of <see cref="Math.Tanh(double)"/></summary>
        public static EDecimal Tanh(this EDecimal x, EContext context)
        {
            if (x.IsNaN())
                return EDecimal.NaN;
            if (x.IsInfinity())
                return x.Sign;
            // Past (digits + 3) ln 10, 1 - |tanh x| = 2 / (e^(2|x|) + 1) is below the last digit, and tanh x is its sign:
            // taken through e^x, past the exponents it was +oo / +oo, NaN, and tan(10^6 i) with it.
            // https://github.com/asc-community/AngouriMath/issues/2698
            if (!context.Precision.IsZero && x.Abs().CompareTo(EDecimal.FromEInteger(context.Precision.Add(3)).Multiply(lnTenAbove)) > 0)
                return x.Sign;
            var y = x.Exponential(context);
            var yy = EDecimal.One.Divide(y, context);
            return y.Subtract(yy, context).Divide(y.Add(yy, context), context);
        }

        // End of https://github.com/raminrahimzada/CSharp-Helper-Classes/blob/ffbb33c1ee90ce12357c72fa65f2510a09834693/Math/DecimalMath/DecimalMath.cs

        /// <summary>Rounds half up to nearest integer</summary>
        public static EDecimal Round(this EDecimal x) => x.RoundToExponent(0, ERounding.HalfUp);
        /// <summary>Rounds towards zero to nearest integer</summary>
        public static EDecimal Truncate(this EDecimal x) => x.RoundToExponent(0, ERounding.Down);
        /// <summary>Splits decimal into integral part and fractional part.
        /// The fractional part is guaranteed to be positive.</summary>
        public static (EInteger Integral, EDecimal Fractional) SplitDecimal(this EDecimal x)
        {
            var integral = x.Floor().ToEInteger();
            return (integral, x - integral);
        }
        /// <summary>If there is a fractional part, returns the next smallest integer</summary>
        public static EDecimal Ceiling(this EDecimal x) => x.RoundToExponent(0, ERounding.Ceiling);
        /// <summary>If there is a fractional part, returns the previous largest integer</summary>
        public static EDecimal Floor(this EDecimal x) => x.RoundToExponent(0, ERounding.Floor);
        /// <summary>
        /// Rounds to the nearest integer, a tie going to the even one — what
        /// <see cref="Entity.Roundf"/> means by rounding.
        /// </summary>
        /// <remarks>
        /// Distinct from <see cref="Round(EDecimal)"/> just above, which is half <i>up</i>
        /// and is what the numeric helpers around it want. The two disagree at every tie:
        /// half up sends 5/2 to 3, half to even sends it to 2. Python, SymPy, Mathematica
        /// and IEEE 754 all mean the latter by "round".
        /// </remarks>
        public static EDecimal RoundHalfEven(this EDecimal x) => x.RoundToExponent(0, ERounding.HalfEven);

        // Based on https://github.com/eobermuhlner/big-math/blob/ba75e9a80f040224cfeef3c2ac06390179712443/ch.obermuhlner.math.big/src/main/java/ch/obermuhlner/math/big/BigDecimalMath.java

        /// <summary>
        /// The factorials computed so far, as a snapshot nobody mutates: <c>[i]</c> is <c>i!</c>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// This was a <see cref="List{T}"/> grown in place under a lock, read without one. That is
        /// not a safe pattern for <see cref="List{T}"/> and the failure is silent rather than an
        /// exception: <c>Add</c> reallocates the backing array, so a reader outside the lock can
        /// see the <em>new</em> <c>Count</c> against the <em>old</em> array and return a value for
        /// a different index — a wrong factorial, well-formed and enormous, from a method that
        /// cannot fail. The last <c>return</c> was outside the lock as well.
        /// </para>
        /// <para>
        /// An array published by a single reference write fixes it without making readers wait.
        /// A reader takes the reference once — that read is atomic — and then indexes an array
        /// that is never written again, so it sees either the old complete snapshot or the new
        /// one and never a half-grown one. The shared <see cref="IEnumerator{T}"/> that used to
        /// carry the running product went with it: one enumerator advanced from several threads
        /// is the same defect in a second place.
        /// </para>
        /// </remarks>
        [ConcurrentField] static volatile EInteger[] factorialCache = new[] { EInteger.One };

        /// <summary>What the writers of <see cref="factorialCache"/> take; readers take nothing.</summary>
        [ConstantField] static readonly object factorialCacheLock = new object();

        /// <summary>
        /// Spouge's constants per precision. A <see cref="ConcurrentDictionary{TKey, TValue}"/>
        /// because the reader here had the same shape as the one above — an unsynchronised
        /// <c>TryGetValue</c> racing an <c>Add</c> made under a lock, which for
        /// <see cref="Dictionary{TKey, TValue}"/> is undefined rather than merely stale.
        /// </summary>
        [ConcurrentField] static readonly ConcurrentDictionary<int, EDecimal[]> spougeFactorialConstantsCache = new ConcurrentDictionary<int, EDecimal[]>();

        /**
            <summary>
            Calculates the factorial of the specified integer argument.
            <para>factorial = 1 * 2 * 3 * ... n</para>
            </summary>
            <param name="n">The <see cref="int"/>.</param>
            <returns>The factorial <see cref="EInteger"/>.</returns>
            <exception cref="ArgumentOutOfRangeException">Thrown if x &lt; 0</exception>
        */
        public static EInteger Factorial(int n)
        {
            if (n < 0)
                throw new ArgumentOutOfRangeException(nameof(n), "Illegal factorial(n) for n < 0: n = " + n);
            // Past the cached ones it is a balanced product, and it is not kept. The cache held
            // every factorial up to the largest asked for, so (10^5)! left 8.6 GB behind after a
            // full collection, and took 21 s multiplying the whole running product by one factor
            // at a time. https://github.com/asc-community/AngouriMath/pull/2327#issuecomment-6575158568
            if (n > MaxCachedFactorial)
                return EInteger.FromBytes(ProductOfRange(1, n).ToByteArray(), littleEndian: true);
            // One volatile read, then an array that is never written again.
            var cache = factorialCache;
            if (n < cache.Length)
                return cache[n];
            lock (factorialCacheLock)
            {
                // Re-read inside the lock: another writer may have published a longer one.
                cache = factorialCache;
                if (n < cache.Length)
                    return cache[n];
                var grown = new EInteger[n + 1];
                Array.Copy(cache, grown, cache.Length);
                var running = grown[cache.Length - 1];
                for (var i = cache.Length; i <= n; i++)
                    grown[i] = running *= i;
                // The publishing write. Everything above happened to an array no reader has.
                factorialCache = grown;
                return grown[n];
            }
        }

        /// <summary>
        /// The largest factorial kept in <see cref="factorialCache"/>. Every one below it is kept as
        /// well, half a megabyte in all at this bound; their total size grows as the square of it.
        /// </summary>
        private const int MaxCachedFactorial = 1000;

        /// <summary>
        /// <c>from (from + 1) ... to</c>, for <c>1 &lt;= from &lt;= to + 1</c>, as a balanced tree of
        /// products, so that the multiplications are of numbers of like size. Multiplying a running
        /// product by one small factor at a time copies the whole product every time. In
        /// <see cref="System.Numerics.BigInteger"/>, whose multiplication of large numbers is
        /// subquadratic: 1 2 ... 10^5 takes 0.1 s and 7 MB there, and 0.44 s and 453 MB in
        /// <see cref="EInteger"/>.
        /// </summary>
        private static System.Numerics.BigInteger ProductOfRange(int from, int to)
        {
            if (to - from < 16)
            {
                var product = System.Numerics.BigInteger.One;
                for (var i = from; i <= to; i++)
                    product *= i;
                return product;
            }
            var middle = from + (to - from) / 2;
            return ProductOfRange(from, middle) * ProductOfRange(middle + 1, to);
        }

        public static EInteger Factorial(this EInteger n) =>
            n.CanFitInInt32()
            ? Factorial(n.ToInt32Checked())
            : throw new InvalidNumberException(
                $"A factorial argument has to fit in an int32, and this one is {n.GetUnsignedBitLengthAsEInteger()} bits wide");

        /**
         * <summary>
         * Calculates the factorial of the specified <see cref="EDecimal"/>.
         *
         * <para>This implementation uses
         * <a href="https://en.wikipedia.org/wiki/Spouge%27s_approximation">Spouge's approximation</a>
         * to calculate the factorial for non-integer values.</para>
         *
         * <para>This involves calculating a series of constants that depend on the desired precision.
         * Since this constant calculation is quite expensive (especially for higher precisions),
         * the constants for a specific precision will be cached
         * and subsequent calls to this method with the same precision will be much faster.</para>
         *
         * <para>It is therefore recommended to do one call to this method with the standard precision of your application during the startup phase
         * and to avoid calling it with many different precisions.</para>
         *
         * <para>See: <a href="https://en.wikipedia.org/wiki/Factorial#Extension_of_factorial_to_non-integer_values_of_argument">Wikipedia: Factorial - Extension of factorial to non-integer values of argument</a></para>
         * </summary>
         *
         * <param name="x">The <see cref="EDecimal"/></param>
         * <param name="mathContext">The <see cref="EContext"/> used for the result</param>
         * <returns>The factorial <see cref="EDecimal"/></returns>
         * <exception cref="ArgumentOutOfRangeException">Thrown when the precision of the <paramref name="mathContext"/> is outside the int32 range</exception>
         * <seealso cref="Factorial(int)"/>
         * <seealso cref="Gamma(EDecimal, EContext)"/>
         */
        public static EDecimal Factorial(this EDecimal x, EContext mathContext)
        {
            if (x.IsPositiveInfinity())
                return x;
            if (!x.IsFinite)
                return EDecimal.NaN;
            // A negative whole number is a pole, however large. The test sat inside the int32 range,
            // so one below it went to the reflection formula, where sin(pi x) is a residual and the
            // quotient rounded to 0: gamma(-10^10) was 0. Sign, not IsNegative, since (-0)! is 1.
            // https://github.com/asc-community/AngouriMath/issues/2824
            if (x.IsInteger() && x.Sign < 0)
                return EDecimal.NaN;
            // A whole number is answered exactly while its factorial is cached; past the cache the
            // approximation below takes it, as it took anything past an int32, since an exact
            // factorial only to be rounded costs its every digit: that of 479001600 has four
            // billion, and was built before rounding to a hundred.
            if (x.IsInteger() && x.CompareTo(EDecimal.FromInt32(MaxCachedFactorial)) <= 0)
                return EDecimal.FromEInteger(Factorial(x.ToInt32Unchecked())).RoundToPrecision(mathContext);

            if (!mathContext.Precision.CanFitInInt32())
                throw new WrongNumberOfArgumentsException($"The precision of the {nameof(mathContext)} is outside the int32 range");

            var precision = mathContext.Precision.ToInt32Checked();
            var mc = FactorialWorkingContext(precision);
            // Spouge's approximation holds right of zero. Left of it, the reflection formula
            // x! = pi x/(sin(pi x) (-x)!) asks it at -x. Used left of zero it lost its digits as x
            // neared -a, and past -a had none: at 30 digits (-38.0785)! was -3.1e-35, where it is
            // 7.03e-43. https://github.com/asc-community/AngouriMath/issues/1614
            if (x.IsNegative)
                return Reflected(x, AWholeNumberApart(x), precision, mc).RoundToPrecision(mathContext);
            return SpougeFactorial(x, precision, mc).RoundToPrecision(mathContext);
        }

        /// <summary>
        /// <c>q!</c> for a negative rational <paramref name="q"/> that is not whole, by the reflection formula with
        /// <c>q</c>'s distance from its nearest whole number taken exactly. Written out to the digits first, <c>q</c>
        /// near a pole was the pole: <c>gamma(10^-101)</c>, <c>(-1 + 10^-101)!</c>, was NaN, where it is <c>10^101</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2874
        /// </summary>
        internal static EDecimal FactorialOfANegativeFraction(ERational q, EContext mathContext)
        {
            if (!mathContext.Precision.CanFitInInt32())
                throw new WrongNumberOfArgumentsException($"The precision of the {nameof(mathContext)} is outside the int32 range");
            var precision = mathContext.Precision.ToInt32Checked();
            var mc = FactorialWorkingContext(precision);
            return Reflected(q.ToEDecimal(mc), AWholeNumberApart(q, mc), precision, mc).RoundToPrecision(mathContext);
        }

        /// <summary>
        /// <c>x! = pi x/(sin(pi x) (-x)!)</c> for <c>x &lt; 0</c>, with <c>sin(pi x)</c> taken as
        /// <c>(-1)^m sin(pi (x - m))</c> from <paramref name="apart"/>, <c>x</c> less its nearest whole number <c>m</c>.
        /// </summary>
        private static EDecimal Reflected(EDecimal x, (EDecimal Fraction, bool Odd) apart, int precision, EContext mc)
        {
            var pi = ConstantCache.Lookup(mc).Pi;
            var sin = pi.Multiply(apart.Fraction, mc).Sin(mc);
            return pi.Multiply(x, mc).Divide((apart.Odd ? sin.Negate() : sin).Multiply(SpougeFactorial(x.Negate(), precision, mc), mc), mc);
        }

        /// <summary>
        /// <paramref name="x"/> less its nearest whole number <c>m</c>, exactly, and whether <c>m</c> is odd: so that
        /// the reflection formula's <c>sin(pi x)</c> is taken as <c>(-1)^m sin(pi (x - m))</c>. Taken as the sine of
        /// <c>pi x</c> to the working digits, it was the sine of <c>pi m</c>'s rounding as well, about <c>10^-200</c>,
        /// which near a pole is as large as the sine itself: <c>gamma(10^-150 i)</c> had a real part of <c>-1.1e100</c>,
        /// where it is <c>-0.577</c>. https://github.com/asc-community/AngouriMath/issues/2874
        /// </summary>
        internal static (EDecimal Fraction, bool Odd) AWholeNumberApart(EDecimal x)
        {
            // An infinity or NaN has no whole number to take apart, and is passed on for the sine to answer as it did:
            // ToEInteger of one throws, and the limit of gamma(-ln x) at -oo, which evaluates the factorial at
            // -oo - (1 + pi) i, crashed.
            if (!x.IsFinite)
                return (x, false);
            // Whole already; with a positive exponent a multiple of ten, and written out it would have every digit.
            if (x.Exponent.Sign >= 0)
                return (EDecimal.Zero, x.Exponent.IsZero && !x.UnsignedMantissa.IsEven);
            var whole = x.RoundToExponent(0, ERounding.HalfEven);
            // A whole number with a positive exponent is a multiple of ten.
            return (x.Subtract(whole), whole.Exponent.Sign <= 0 && !whole.ToEInteger().IsEven);
        }

        /// <summary>
        /// As <see cref="AWholeNumberApart(EDecimal)"/>, for an exact rational: the difference is taken exactly and only
        /// then written out to <paramref name="context"/>'s digits, so that <c>-1 + 10^-300</c> is <c>10^-300</c> apart
        /// from <c>-1</c> and not 0, as its decimal to a hundred or two hundred digits is.
        /// </summary>
        internal static (EDecimal Fraction, bool Odd) AWholeNumberApart(ERational q, EContext context)
        {
            // The nearest whole number, floor(q + 1/2).
            var shifted = q.Add(ERational.Create(EInteger.One, EInteger.FromInt32(2)));
            var whole = shifted.ToEInteger();
            if (shifted.IsNegative && !ERational.FromEInteger(whole).Equals(shifted))
                whole = whole.Subtract(EInteger.One);
            return (q.Subtract(ERational.FromEInteger(whole)).ToEDecimal(context), !whole.IsEven);
        }

        /// <summary>
        /// <c>x!</c> by Spouge's approximation with <c>a</c> a tenth over <paramref name="precision"/>,
        /// for <c>Re x &gt;= 0</c>, before any rounding back.
        /// https://en.wikipedia.org/wiki/Spouge%27s_approximation
        /// </summary>
        private static EDecimal SpougeFactorial(EDecimal x, int precision, EContext mc)
        {
            var a = precision * 13 / 10;
            var constants = GetSpougeFactorialConstants(a);
            var factor = constants[0];
            for (int k = 1; k < a; k++)
                factor = factor.Add(constants[k].Divide(x.Add(k), mc));
            var result = x.Add(a).Pow(x.Add(0.5m), mc);
            result = result.Multiply(x.Negate().Subtract(a).Exp(mc));
            return result.Multiply(factor);
        }

        /// <summary>
        /// The factorial's working context: twice <paramref name="precision"/>'s digits, and no bound on
        /// the exponent. The caller's context bounded it, so an intermediate past its ceiling or below
        /// its floor lost its digits though the value fit: at the default precision <c>(400.5)!</c> was
        /// <c>+oo</c>, where it is <c>1.28e870</c>. One per precision, so that the constants the library
        /// caches per context stay few. https://github.com/asc-community/AngouriMath/issues/1614
        /// </summary>
        internal static EContext FactorialWorkingContext(int precision)
            => factorialWorkingContexts.GetOrAdd(precision, static precision
                => EContext.ForPrecision(precision << 1).WithRounding(ERounding.HalfEven).WithUnlimitedExponents());
        [ConcurrentField] private static readonly ConcurrentDictionary<int, EContext> factorialWorkingContexts = new();

        // GetOrAdd may run the factory more than once for one key under contention, and that is
        // harmless here: the constants are a pure function of `a`, so the losers are wasted work
        // rather than a different answer. What it cannot do is hand back another key's entry.
        internal static EDecimal[] GetSpougeFactorialConstants(int a)
            => spougeFactorialConstantsCache.GetOrAdd(a, static a =>
            {
                var constants = new EDecimal[a];
                var mc = EContext.ForPrecision(a * 15 / 10);

                constants[0] = EDecimal.PI(mc).Multiply(2, mc).Sqrt(mc);

                // c_k = (-1)^(k - 1) (a - k)^(k - 1)/(k - 1)! sqrt(a - k) e^(a - k), the first factor a ratio of exact
                // integers and e^(a - k) a product of e's, with digits to spare for the a multiplications that make it.
                // With a power of a - k to k - 1/2 and an exponential for each k, the constants for 300 digits took 20
                // seconds, and for 600 digits 218.
                var work = EContext.ForPrecision(a * 15 / 10 + 10);
                var e = EDecimal.One.Exp(work);
                var powersOfE = new EDecimal[a];
                powersOfE[0] = EDecimal.One;
                for (int m = 1; m < a; m++)
                    powersOfE[m] = powersOfE[m - 1].Multiply(e, work);
                for (int k = 1; k < a; k++)
                {
                    var m = a - k;
                    var ck = EDecimal.FromEInteger(EInteger.FromInt32(m).Pow(k - 1)).Divide(EDecimal.FromEInteger(Factorial(k - 1)), work)
                        .Multiply(EDecimal.FromInt32(m).Sqrt(work), work)
                        .Multiply(powersOfE[m], work)
                        .RoundToPrecision(mc);
                    constants[k] = k % 2 == 0 ? ck.Negate() : ck;
                }

                return constants;
            });
        /**
	     * <summary>
	     * Calculates the gamma function of the specified <see cref="EDecimal"/>.
	     *
	     * This implementation uses <see cref="Factorial(EDecimal, EContext)"/> internally,
	     * therefore the performance implications described there apply also for this method.
	     *
	     * </summary>
	     * <para>See: <a href="https://en.wikipedia.org/wiki/Gamma_function">Wikipedia: Gamma function</a></para>
	     * <param name="x">The <see cref="EDecimal"/></param>
	     * <param name="mathContext">The <see cref="EContext"/> used for the result</param>
	     * <returns>The gamma <see cref="EDecimal"/></returns>
         * <exception cref="ArgumentOutOfRangeException">Thrown when the precision of the <paramref name="mathContext"/> is outside the <see cref="int"/> range</exception>
	     */
        public static EDecimal Gamma(this EDecimal x, EContext mathContext) => Factorial(x.Subtract(EDecimal.One), mathContext);

        public static BigInteger ToBigInteger(this EInteger x) => new BigInteger(x.ToBytes(true));
    }
}