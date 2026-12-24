//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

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
}
