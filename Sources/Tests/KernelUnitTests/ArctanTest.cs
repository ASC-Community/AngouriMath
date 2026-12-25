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
using static AngouriMath.Kernel.Term;

namespace AngouriMath.KernelTests;

public class ArctanTest
{
    private static readonly Rational Tiny = new(1, BigInteger.Pow(10, 300));

    private static void Is(Sign expected, Term term) => Assert.Equal(expected, Decide.SignOf(term));

    /// <summary>The enclosure holds a number that begins with these digits, and is at most 2^-(digits - 20) wide.</summary>
    private static void Begins(string number, Term term)
    {
        var scale = BigInteger.Pow(10, number.Length - number.IndexOf('.') - 1);
        var from = new Rational(BigInteger.Parse(number.Replace(".", "")), scale);
        foreach (var digits in new[] { 64, 100, 256, 1000 })
        {
            var e = Enclosure.Of(term, digits)!.Value;
            Assert.True((e.High - from).Sign >= 0 && (e.Low - from - new Rational(1, scale)).Sign <= 0, $"{digits}: {e}");
            Assert.True(((e.High - e.Low) * (BigInteger.One << (digits - 20)) - 1).Sign < 0, $"{digits}: {e}");
        }
    }

    [Fact] public void OfAHalf() => Begins("0.46364760900080611621425623146121440", Arctan(new Rational(1, 2)));
    [Fact] public void Of2() => Begins("1.10714871779409050301706546017853704", Arctan(2));
    [Fact] public void OfMinus2() => Begins("1.10714871779409050301706546017853704", -1 * Arctan(-2));
    // pi/4 = 0.78539816339744830961566084581987572...
    [Fact] public void Of1() => Begins("0.78539816339744830961566084581987572", Arctan(1));
    [Fact] public void OfARoot() => Begins("1.04719755119659774615421446109316762", Arctan(Sqrt(3)));

    [Fact] public void Of0() => Is(Sign.Zero, Arctan(0));
    // x - x^3/3 < arctan x < x for x above 0. For x = 1/10 that is between 0.09966 and 0.1.
    [Fact] public void OfATenth() { Is(Sign.Negative, Arctan(new Rational(1, 10)) - new Rational(1, 10)); Is(Sign.Positive, Arctan(new Rational(1, 10)) - new Rational(9966, 100000)); }
    [Fact] public void OfATinyNumber() { Is(Sign.Positive, Arctan(Tiny)); Is(Sign.Positive, Tiny - Arctan(Tiny)); Is(Sign.Negative, Arctan(-Tiny)); }
    // pi/2 - arctan x = arctan(1/x), which is just below 1/x.
    [Fact] public void OfAHugeNumber() { Is(Sign.Negative, Arctan(1 / Tiny) - Pi / 2); Is(Sign.Positive, Arctan(1 / Tiny) - Pi / 2 + Tiny); Is(Sign.Positive, Arctan(-1 / Tiny) + Pi / 2); }
    [Fact] public void OfAnEvenLargerNumber() => Is(Sign.Positive, Arctan((Rational)(BigInteger.One << 100_000)) - new Rational(157, 100));
    // tan has the same value at t and at t + pi, but only one of the two is the arctangent.
    [Fact] public void OfTan2IsNot2() { Is(Sign.Negative, Arctan(Sin(2) / Cos(2))); Begins("1.14159265358979323846264338327950288", -1 * Arctan(Sin(2) / Cos(2))); }

    /// <summary>The guess is as good as the enclosure asks for, also just below a power of 3, as its digits triple.</summary>
    [Fact] public void IsNarrowAtEachPrecision()
    {
        foreach (var x in new[] { new Rational(1, 1000), new Rational(1, 2), 1, new Rational(5, 2), 1000 })
            foreach (var digits in new[] { 8, 9, 26, 27, 64, 80, 81, 240, 243, 256, 728, 729, 730, 1024, 2187 })
                Assert.True(Enclosure.Of(Arctan(x), digits) is { Low: var low, High: var high } && (high - low - new Rational(40, BigInteger.One << digits)).Sign < 0, $"arctan({x}) at {digits} digits");
    }

    // Nothing here knows a value of arctan, or that tan and arctan undo each other.
    [Fact] public void Arctan1IsAQuarterOfPi() => Is(Sign.Unknown, 4 * Arctan(1) - Pi);
    [Fact] public void TanOfArctan2Is2() => Is(Sign.Unknown, Sin(Arctan(2)) / Cos(Arctan(2)) - 2);
    [Fact] public void OfSomethingWithoutAValue() { Is(Sign.Unknown, Arctan(Ln(0))); Is(Sign.Unknown, Arctan(Sqrt(-1)) + 5); Is(Sign.Unknown, Arctan(Ln(0)) - Arctan(Ln(0))); }
    // The bound that proves a number with roots to be 0 says nothing about arctan.
    [Fact] public void OfEqualNumbers() { Is(Sign.Zero, Arctan(Sqrt(8)) - Arctan(2 * Sqrt(2))); Is(Sign.Positive, Arctan(2 + Tiny) - Arctan(2)); Is(Sign.Unknown, Arctan(2) + Arctan(-2)); }

    // ---- each rounding goes the right way. With few digits a step that is rounded the wrong way shows.

    // arctan x, known better than any enclosure below
    private static Enclosure Fine(Rational x) => Enclosure.Of(Arctan(x), 200)!.Value;

    private static void Holds(Enclosure rough, Enclosure fine, string about) => Assert.True((rough.Low - fine.Low).Sign <= 0 && (rough.High - fine.High).Sign >= 0, about);

    [Fact] public void FromPoorGuesses()
    {
        foreach (var x in new Rational[] { 0, new(1, 7), 1, 3, 1000 })
        {
            var (fine, found) = (Fine(x), 0);
            foreach (var digits in new[] { 6, 8, 12, 20 })
                for (var off = -150; off <= 150; off++)
                    if (Enclosure.Arctan(x, fine.Low + new Rational(off, 401), digits) is { } e)
                    {
                        found++;
                        Holds(e, fine, $"arctan {x} from {off} with {digits}");
                    }
            Assert.True(found > 300, $"arctan {x}: {found}");
        }
    }

    // Guesses that are off by almost exactly the margin, so that one end is too close to arctan x for these digits.
    [Fact] public void FromGuessesAtTheEdge()
    {
        foreach (var x in new Rational[] { new(1, 7), 1, 3, 1000 })
            foreach (var digits in new[] { 6, 8, 12 })
                for (var (fine, margin) = (Fine(x), new Rational(16, 1 << digits)); (margin - 1).Sign < 0; margin *= 16)
                    for (var off = -100; off <= 100; off++)
                        foreach (var (side, step) in new[] { (-1, 30), (1, 30), (-1, 1000), (1, 1000) })
                            if (Enclosure.Arctan(x, fine.Low + side * margin + new Rational(off, step << digits), digits) is { } e)
                                Holds(e, fine, $"arctan {x}, {side} times {margin} and {off}/{step} off, with {digits}");
    }

    // sin b - x cos b goes from below to above 0 at arctan x + 2 pi and at arctan x - 2 pi too.
    [Fact] public void OtherAnglesWithThisTangentAreNotTheArctangent()
    {
        var pi = Enclosure.Of(Pi, 200)!.Value.Low;
        foreach (var x in new Rational[] { 0, new(1, 7), 1, 1000 })
            foreach (var digits in new[] { 8, 20, 64 })
            {
                var arctan = Fine(x).Low;
                Assert.NotNull(Enclosure.Arctan(x, arctan, digits));
                foreach (var turns in new[] { -4, -3, -2, -1, 1, 2, 3, 4 }) Assert.Null(Enclosure.Arctan(x, arctan + turns * pi, digits));
            }
    }

    // A number that is known only roughly: the arctangent of each number in its enclosure is in the result.
    [Fact] public void OfARoughNumber()
    {
        foreach (var x in from q in Enumerable.Range(1, 9) from p in Enumerable.Range(-20, 41) select new Rational(p, q))
            foreach (var digits in new[] { 5, 8, 16, 20 })
            {
                // This is exactly x, but its enclosure is some thousand times as wide as the last digit. The margin around a guess is 16 times as wide.
                var rough = 1000 * Sqrt(2) - 1000 * Sqrt(2) + x;
                var (from, to) = (Enclosure.Of(rough, digits)!.Value.Low, Enclosure.Of(rough, digits)!.Value.High);
                var arctan = Enclosure.Of(Arctan(rough), digits)!.Value;
                foreach (var inside in new[] { from, x, to }) Holds(arctan, Fine(inside), $"arctan {inside} with {digits}");
            }
    }

    // ---- arcsin and arccos, which the reader writes with arctan

    private static (string? Status, string? Claim) Check(string left, string relation, string right)
    {
        var answer = JsonNode.Parse(Claims.Check(new JsonObject { ["left"] = left, ["relation"] = relation, ["right"] = right }.ToJsonString()))!;
        return ((string?)answer["status"], (string?)answer["claim"]);
    }

    private static void Between(string low, string number, string high) { Assert.Equal("proved", Check(low, "<", number).Status); Assert.Equal("proved", Check(number, "<", high).Status); }

    [Theory]
    [InlineData("arctan(1/2)", "arctan(1/2) = 0")]
    [InlineData("arcsin(3/5)", "2*arctan(3/5/(1 + sqrt(16/25))) = 0")]
    [InlineData("arccos(3/5)", "pi/2 - 2*arctan(3/5/(1 + sqrt(16/25))) = 0")]
    public void WhatIsRead(string text, string claim) => Assert.Equal(("refuted", claim), Check(text, "=", "0"));

    [Theory]
    [InlineData("0.5235987", "arcsin(1/2)", "0.5235988")]     // pi/6
    [InlineData("-0.5235988", "arcsin(-1/2)", "-0.5235987")]
    [InlineData("1.0471975", "arccos(1/2)", "1.0471976")]     // pi/3
    [InlineData("2.0943951", "arccos(-1/2)", "2.0943952")]    // 2 pi/3
    [InlineData("0.2526802", "arcsin(1/4)", "0.2526803")]
    [InlineData("1.3181160", "arccos(1/4)", "1.3181161")]
    // The ends: pi/2 and -pi/2, 0 and pi.
    [InlineData("1.5707963", "arcsin(1)", "1.5707964")]
    [InlineData("-1.5707964", "arcsin(-1)", "-1.5707963")]
    [InlineData("-10^(-99)", "arccos(1)", "10^(-99)")]
    [InlineData("3.1415926", "arccos(-1)", "3.1415927")]
    [InlineData("1.5707963", "arcsin(sqrt(4)/2)", "1.5707964")]
    // For a small d, arccos(1 - d) is just above sqrt(2 d).
    [InlineData("1.41421356*10^(-40)", "arccos(1 - 10^(-80))", "1.41421357*10^(-40)")]
    [InlineData("pi - 1.41421357*10^(-40)", "arccos(10^(-80) - 1)", "pi - 1.41421356*10^(-40)")]
    public void ArcsinAndArccos(string low, string number, string high) => Between(low, number, high);

    // Each is 0 by algebra, as arcsin x is the same letter in both.
    [Fact] public void ArcsinAndArccosTogether() { foreach (var x in new[] { "1", "-1", "0", "3/5", "pi/4", "sin(1)" }) Assert.Equal("proved", Check($"arcsin({x}) + arccos({x})", "=", "pi/2").Status); Assert.Equal("proved", Check("arcsin(0)", "=", "0").Status); }

    [Theory]
    [InlineData("arcsin(1 + 10^(-99))")] [InlineData("arcsin(-1 - 10^(-99))")] [InlineData("arccos(2)")] [InlineData("arccos(-pi)")] [InlineData("arcsin(ln(0))")]
    // This is exactly 1, but the enclosure does not show that it is not above 1.
    [InlineData("arcsin(sqrt(2)*sqrt(2)/2)")]
    public void NotShownToHaveAValue(string text) { foreach (var relation in new[] { "=", "!=", "<", ">", "<=", ">=" }) foreach (var right in new[] { "0", "9", "-9", text }) Assert.Equal("unknown", Check(text, relation, right).Status); }

    [Fact] public void ManyArctangents() => Assert.Equal("declined", Check(string.Join("+", Enumerable.Range(2, 51).Select(n => $"arctan({n})")), ">", "0").Status);

    // tan x holds x twice and arcsin x holds it three times. So with each one inside another the number is two or three times as long.
    [Fact] public void OneInsideAnother()
    {
        foreach (var f in new[] { "arcsin(", "arccos(", "tan(", "arctan(" })
        {
            var time = System.Diagnostics.Stopwatch.StartNew();
            Assert.Equal(f == "arctan(" ? "proved" : "declined", Check(string.Concat(Enumerable.Repeat(f, 40)) + "1/9" + new string(')', 40), "<", "2").Status);
            Assert.True(time.Elapsed < TimeSpan.FromSeconds(20), $"{f}: {time.Elapsed}");
        }
        // x^0 is x/x, so it holds x twice.
        foreach (var power in new[] { "^0)", "^(-0))" }) Assert.Equal("declined", Check(new string('(', 40) + "pi" + string.Concat(Enumerable.Repeat(power, 40)), "=", "1").Status);
    }
}
