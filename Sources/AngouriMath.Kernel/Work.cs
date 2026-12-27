//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;

namespace AngouriMath.Kernel;

/// <summary>Counts the products and sums of numbers, each by about the microseconds it takes, and allows no more beyond a limit.</summary>
/// <remarks>Beyond the limit a product is not worked out, and the result is 0. So nothing may be concluded where there was <see cref="TooMuch"/>.</remarks>
public sealed class Work(double limit)
{
    private double done;

    /// <summary>Whether the limit was passed, so that some results are wrong.</summary>
    public bool TooMuch => done > limit;

    /// <summary>The product, or 0 if there was too much work.</summary>
    public PolynomialInNames Times(PolynomialInNames a, PolynomialInNames b) => Allows((double)a.Terms.Count * b.Terms.Count, a.Length + b.Length, a.MostLetters + b.MostLetters) ? a * b : 0;

    /// <summary>The sum, or 0 if there was too much work.</summary>
    public PolynomialInNames Plus(PolynomialInNames a, PolynomialInNames b) => Allows((double)a.Terms.Count + b.Terms.Count, a.Length + b.Length, (a.MostLetters + b.MostLetters) / 4) ? a + b : 0;

    internal Polynomial Times(Polynomial a, Polynomial b) => Allows((double)a.Coefficients.Count * b.Coefficients.Count, Length(a) + Length(b)) ? a * b : new();
    internal Polynomial Plus(Polynomial a, Polynomial b) => Allows(b.Coefficients.Count, Length(a) + Length(b)) ? a + b : new();

    /// <summary>Counts so many products of numbers, with so many bits together, and with so many letters in both factors. False if there was too much work.</summary>
    public bool Allows(double products, double bits, int letters = 0)
    {
        // Each fraction is brought to lowest terms, and for long numbers that takes the square of their length. Measured on one computer.
        // The letters of each product are put in order. That takes about 1 for each 150, and for up to 200 it is in the 1 already. A sum does not do that, and takes less.
        done += products * (1 + bits / 100 + bits * bits / 1_600_000 + Math.Max(0, letters - 200) / 150.0);
        return !TooMuch;
    }

    internal static long Length(Polynomial p) => Length(p.Coefficients);

    /// <summary>The bits of the longest numerator and of the common denominator of all.</summary>
    internal static long Length(IEnumerable<Rational> numbers)
        => numbers.Select(c => c.Numerator.GetBitLength()).DefaultIfEmpty().Max()
           + numbers.Aggregate(BigInteger.One, (all, c) => all / BigInteger.GreatestCommonDivisor(all, c.Denominator) * c.Denominator).GetBitLength();
}
