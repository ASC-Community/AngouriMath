//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;
using System.Text.Json.Nodes;
using AngouriMath.Kernel;
using AngouriMath.Kernel.Json;
using Xunit;

namespace AngouriMath.KernelTests;

/// <summary>Of a number with thousands of digits, only the first ones are used.</summary>
public class LongNumbersTest
{
    private static readonly BigInteger one = BigInteger.One;

    private static Rational Pow(Rational x, int n) => new(BigInteger.Pow(x.Numerator, n), BigInteger.Pow(x.Denominator, n));

    public static readonly TheoryData<string, BigInteger, BigInteger> Long = new()
    {
        { "both are long", BigInteger.Pow(3, 30000), BigInteger.Pow(7, 10000) },
        { "both are long, below 0", -BigInteger.Pow(3, 30000), BigInteger.Pow(7, 10000) },
        { "the numerator is long", BigInteger.Pow(3, 5000), 7 },
        { "the denominator is long", 7, BigInteger.Pow(3, 5000) },
        { "the denominator is long, below 0", -1, BigInteger.Pow(3, 5000) },
        { "a power of 2", one << 30000, 3 },
        { "a power of 2, below 0", -(one << 30000), 3 },
        { "one less than a power of 2", (one << 30000) - 1, 3 },
        { "one more than a power of 2, below 0", -(one << 30000) - 1, 3 },
        { "just below -1", -BigInteger.Pow(10, 400) - 1, BigInteger.Pow(10, 400) },
        { "a denominator that is one less than a power of 2", 5, (one << 30000) - 1 },
        { "one over a power of 2", 5, one << 30000 },
        { "one bit too long", (one << 1088) + 1, 3 },
        { "one bit too long, below the line", 3, (one << 1088) + 1 }
    };

    [Theory, MemberData(nameof(Long))]
    public void IsEnclosed(string why, BigInteger n, BigInteger d)
    {
        var x = new Rational(n, d);
        var (low, high) = (Enclosure.Of(x, 64)!.Value.Low, Enclosure.Of(x, 64)!.Value.High);
        Assert.True(low <= x && x <= high, why);
        Assert.True(low.Sign == x.Sign && high.Sign == x.Sign, why);
        Assert.True((high - low) / (x.Sign * x) < new Rational(1, one << 1080), why);
        // This is what a function takes its time for. Zeros at the end take none.
        foreach (var end in new[] { low, high })
            Assert.True((end.Numerator >> (int)BigInteger.TrailingZeroCount(end.Numerator)).GetBitLength() <= 1089 && (end.Denominator.IsPowerOfTwo || end.Denominator.GetBitLength() <= 1089), why);
    }

    [Theory]
    [InlineData(64)]
    [InlineData(256)]
    public void AShorterOneIsExact(int bits)
    {
        var longest = (one << (bits + 1024)) - 1;
        foreach (var x in new Rational[] { 0, 1, new(-2, 3), longest, new(-longest, 2), new(1, longest), new(-2, longest), new(longest - 1, longest) })
            Assert.Equal(new Enclosure(x, x), Enclosure.Of(x, bits));
    }

    // The value of a function is as exact as it was: the first is larger by some 10^(-30), and the enclosure is far narrower.
    [Fact]
    public void Functions()
    {
        var x = Pow(new Rational(BigInteger.Pow(10, 100) + 1, BigInteger.Pow(10, 100)), 300);
        var more = x + new Rational(1, BigInteger.Pow(10, 30));
        foreach (var f in new Func<Term, Term>[] { Term.Ln, Term.Arctan, Term.Sin, Term.Exp, Term.Sqrt, a => a, a => a / 7, a => a * a })
            Assert.True(Enclosure.Of(f(x), 128)!.Value.High < Enclosure.Of(f(more), 128)!.Value.Low);
    }

    [Theory]
    [InlineData("""{"left": "x + ln(((1+10^(-100))^100)^3)", "relation": "=", "right": "x + 0*a + ln(((1+10^(-100))^100)^3)", "for_all": ["x", "a"]}""", "proved")]
    [InlineData("""{"left": "x + ln(((1+10^(-100))^100)^3)", "relation": "=", "right": "x + ln(((1+10^(-100))^100)^3 + 10^(-30))", "for_all": "x"}""", "refuted")]
    [InlineData("""{"left": "ln(((1+10^(-100))^100)^3)", "relation": ">", "right": "299*10^(-100)"}""", "proved")]
    [InlineData("""{"left": "ln(((1+10^(-100))^100)^3)", "relation": "<", "right": "300*10^(-100)"}""", "proved")]
    [InlineData("""{"left": "((1+10^(-100))^100)^3 * sqrt(2)", "relation": "=", "right": "sqrt(2)*((1+10^(-100))^100)^3"}""", "proved")]
    // Two fractions are compared exactly.
    [InlineData("""{"left": "1+(10^(-100))^50", "relation": ">", "right": "1"}""", "proved")]
    [InlineData("""{"left": "1-(10^(-100))^50", "relation": ">=", "right": "1"}""", "refuted")]
    [InlineData("""{"left": "(10^(-100))^50", "relation": "=", "right": "(10^(-100))^50"}""", "proved")]
    [InlineData("""{"integral_of": "1/(x-(10^(-100))^25)", "from": "0", "to": "1", "is": "none", "pole": "(10^(-100))^25"}""", "proved")]
    [InlineData("""{"integral_of": "1/((x-(10^(-100))^25)*cos(x))", "from": "0", "to": "1", "is": "none", "pole": "(10^(-100))^25"}""", "proved")]
    [InlineData("""{"integral_of": "1/(x-(10^(-100))^25)", "from": "0", "to": "1", "is": "none", "pole": "(10^(-100))^26"}""", "unknown")]
    // Next to a root there is an end to it.
    [InlineData("""{"left": "sqrt(2)+(10^(-100))^50", "relation": ">", "right": "sqrt(2)"}""", "unknown")]
    public void Claims(string request, string status) => Assert.Equal(status, (string)JsonNode.Parse(Kernel.Json.Claims.Check(request))!["status"]!);
}
