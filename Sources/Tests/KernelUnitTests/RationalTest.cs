//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Globalization;
using System.Numerics;
using AngouriMath.Kernel;
using Xunit;

namespace AngouriMath.KernelTests;

public sealed class RationalTest
{
    [Theory]
    [InlineData(6, 4, 3, 2)]
    [InlineData(6, -4, -3, 2)]
    [InlineData(0, -5, 0, 1)]
    public void LowestTermsWithAPositiveDenominator(int n, int d, int numerator, int denominator)
    {
        var r = new Rational(n, d);
        Assert.Equal((numerator, denominator), ((int)r.Numerator, (int)r.Denominator));
    }

    [Fact] public void NoZeroDenominator() => Assert.Throws<DivideByZeroException>(() => new Rational(1, 0));
    [Fact] public void TheDefaultValueIsZero() => Assert.Equal(default, new Rational(0, 7));

    [Fact]
    public void Arithmetic()
    {
        Rational half = new(1, 2), third = new(1, 3);
        Assert.Equal(new(5, 6), half + third);
        Assert.Equal(new(1, 6), half - third);
        Assert.Equal(new(1, 6), half * third);
        Assert.Equal(new(3, 2), half / third);
    }

    [Fact]
    public void Order()
    {
        // From below: each is less than all that follow. A default value has the denominator 0 stored.
        Rational[] all = [-2, new(-1, 2), new(-1, 3), default, new(1, 3), new(1, 2), 2];
        for (var i = 0; i < all.Length; i++)
            for (var j = 0; j < all.Length; j++)
            {
                Assert.Equal(i < j, all[i] < all[j]);
                Assert.Equal(i > j, all[i] > all[j]);
                Assert.Equal(i <= j, all[i] <= all[j]);
                Assert.Equal(i >= j, all[i] >= all[j]);
            }
    }

    [Fact]
    public void TheMinusSignIsTheSameInEveryCountry()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new("sv-SE");
            Assert.Equal("-1/2", new Rational(1, -2).ToString());
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void SquareRootsOfAllSmallFractionsAndOfALargeOne()
    {
        for (var n = -4; n <= 400; n++)
            for (var d = 1; d <= 20; d++)
            {
                var r = new Rational(n, d);
                var expected = Enumerable.Range(0, 401).Where(k => k * k == (int)r.Numerator).ToList();
                var below = Enumerable.Range(1, 20).Where(k => k * k == (int)r.Denominator).ToList();
                Assert.Equal(expected.Count > 0 && below.Count > 0 ? new Rational(expected[0], below[0]) : null, r.ExactSquareRoot());
            }
        var large = BigInteger.Pow(10, 60) + 7;
        Assert.Equal(new Rational(large, 3), new Rational(large * large, 9).ExactSquareRoot());
        Assert.Null(new Rational(large * large + 1, 9).ExactSquareRoot());
    }

    // Every n up to 5000, and numbers on both sides of large squares.
    [Fact] public void TheSquareRootRoundedDown()
    {
        var numbers = Enumerable.Range(0, 5000).Select(n => (BigInteger)n).ToList();
        for (var bits = 10; bits < 700; bits += 23)
            foreach (var root in new[] { BigInteger.One << bits, (BigInteger.One << bits) - 1, (BigInteger.One << bits) / 3 })
                numbers.AddRange([root * root - 1, root * root, root * root + 1, root * root + 2 * root]);
        foreach (var n in numbers)
        {
            var r = Rational.FloorSquareRoot(n);
            Assert.True(r * r <= n && n < (r + 1) * (r + 1), $"{n}");
        }
    }
}
