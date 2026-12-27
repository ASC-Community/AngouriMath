//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Kernel;
using Xunit;

namespace AngouriMath.Checking.Tests;

/// <summary>Answers by cases and with conditions.</summary>
public class CasesTest
{
    private const string OfRootOfA = "arctan(x/sqrt(a))/sqrt(a)", OfRootOfMinusA = "ln(abs((x - sqrt(-a))/(x + sqrt(-a))))/(2 * sqrt(-a))";

    private const string NoNumbers = "there are no numbers for which the conditions hold and all of it has a value";

    private static Checked Antiderivative(string F, string f) => AnswerCheck.IsAntiderivative(F, f, "x");

    private static void Is(CheckStatus status, string leftOut, Checked result) => Assert.Equal((status, leftOut, ""), (result.Status, string.Join(" | ", result.LeftOut), result.Reason));

    [Theory]
    [InlineData($"piecewise({OfRootOfA} provided a > 0, -1/x provided a = 0, {OfRootOfMinusA} provided a < 0) + C", "1/(x^2 + a)")]
    // The same conditions, written in another way. The last one is what is left.
    [InlineData($"piecewise({OfRootOfA} provided 2 * a^3 > 0, -1/x provided a^2 <= 0, {OfRootOfMinusA})", "1/(x^2 + a)")]
    // The second and the third are for no numbers at all: the second as the first comes before it. So nothing can be wrong with them.
    [InlineData("piecewise(x^2/2 provided a > 0, x^3 provided a > 1, x^4 provided 2 * a * b - a^2 - b^2 > 0, x^2/2 provided a <= 0)", "x")]
    // Where a and b are 0, f has no value.
    [InlineData("piecewise(-1/(a * x) provided b = 0 and not a = 0, x/b provided a = 0)", "piecewise(1/(a * x^2 + b) provided a * b = 0)")]
    [InlineData("-1/(2 * (x + a)) provided a - b = 0", "1/(2 * (x + a) * (x + b)) provided a = b")]
    // a is a square root.
    [InlineData("-2/(2 * x + a) provided a^2 = 20", "1/(x^2 + a * x + 5) provided a^2 = 20")]
    [InlineData("x * ln(a * x) - x provided not a = 0", "ln(a * x)")]
    [InlineData("(x^2/2 provided a > 0) provided b > 0", "x provided a > 0 and b > 0")]
    [InlineData("piecewise(x^2/2 provided a^2 = 2 and b^2 = 3, x^2/2)", "x")]
    [InlineData("piecewise(x^2/2 provided a^2 = 2 and a^2 = b, x^2/2)", "x")]
    // F has no value for x = a, x = -a or a x = 0, and f has none there either.
    [InlineData("ln(abs(x - a))", "1/(x - a)")]
    [InlineData("-1/(x^2 - a^2)", "2 * x/(x - a)^2/(x + a)^2")]
    [InlineData("x * ln(a * x) - x", "ln(a * x)")]
    // It has none for a = 2 and b^3 = a. The check does not solve b^3 = 2, but f divides by 0 there too.
    [InlineData("piecewise(x^2/2/(4 - a^2) provided not b^3 = a, x^2/2/(4 - a^2))", "x/(4 - a^2)")]
    // For a = b^2/4 the two have no value for b x = -2.
    [InlineData("-2/(2 * a * x + b) provided 4 * a = b^2 and not a = 0", "1/(1 + b * x + a * x^2) provided 4 * a = b^2 and not a = 0")]
    // For a = 1, and in the next one for b = -1, the two have no value.
    [InlineData("x * (a - 1)/(a - 1)", "(2^a - 2)/(2^a - 2)")]
    [InlineData("x * ln(b * abs(a)) * (b + 1)/(b + 1)", "ln(b * abs(a))")]
    // F has no value for b = 3, and here b is below sqrt(2).
    [InlineData("x + 0/(2^b - 8) provided a^2 = 2 and a > 0 and b < a", "1 provided a^2 = 2 and a > 0 and b < a")]
    // It is 0 for a = c + 1, and here a = c.
    [InlineData("x * (a - c - 1)/(a - c - 1) provided a = b and b = c", "1 provided a = b and b = c")]
    // F has no value for a b = 1, and that is not possible here.
    [InlineData("x * (a * b - 1)/(a * b - 1) provided a > 1 and b > 1", "1 provided a > 1 and b > 1")]
    // x^2 - a x + a^2 is 0 only for a = 0.
    [InlineData("ln(x^2 - a * x + a^2) provided not a = 0", "(2 * x - a)/(x^2 - a * x + a^2) provided not a = 0")]
    // f has a value only for a > 0.
    [InlineData("x^2/2", "x provided a > 0")]
    [InlineData("2 * arctan((2 * x + a)/sqrt(20 - a^2))/sqrt(20 - a^2) provided a^2 < 20", "1/(x^2 + a * x + 5) provided a^2 < 20")]
    public void Proved(string F, string f) => Is(CheckStatus.Proved, "", Antiderivative(F, f));

    [Theory]
    [InlineData("e^(a * x)/a provided not a = 0", "e^(a * x)", "with a = 0: F has no value")]
    [InlineData("piecewise(x^2/2 provided a > 1, x^2/2 provided a < 1)", "x", "with a = 1: F has no value")]
    // What the engine makes of 1/0 > 0 is not asked.
    [InlineData("piecewise(x^2/2 provided 1/a > 0, x^2/2)", "x", "with a = 0: nothing is shown, as the condition 1 / a > 0 has a division by 0")]
    // For a = 0 the answer would be wrong, but the first case is not the answer there.
    [InlineData("piecewise(x^2/2 provided 1/a >= 0, x^2/2)", "piecewise(2 * x provided a = 0, x)", "with a = 0: nothing is shown, as the condition 1 / a >= 0 has a division by 0")]
    // "a > 0 and b > 0" does not hold for a <= 0, and also not for a > 0 and b <= 0.
    [InlineData("piecewise(x^2/2 provided a > 0 and b > 0, x^2/2 provided a <= 0)", "x", "with a > 0 and b <= 0: F has no value")]
    // With a = b = 0 the answer has no value, and f has one.
    [InlineData("piecewise(x^2/2 provided a > 0, x^2/2 provided b > 0)", "x", "with a <= 0 and b <= 0: F has no value")]
    [InlineData("piecewise(x^2/2 provided a > 0, x^2/2 provided sin(a) > 0)", "x", "with a <= 0: nothing is shown, as the condition sin(a) > 0 does not compare two polynomials")]
    [InlineData("piecewise(x^2/2 provided a > 0, Ei(x))", "x", "with a <= 0: nothing is shown, as Eif has no counterpart in the kernel")]
    [InlineData("piecewise(Ei(x) provided a > 0, x^2/2)", "x", "with a > 0: nothing is shown, as Eif has no counterpart in the kernel")]
    [InlineData("piecewise(1/a provided a = 0, x^2/2)", "piecewise(Ei(x) provided a = 0, x)", "with a = 0: F has no value")]
    [InlineData("piecewise(x^2/2 provided a > 0, x^2/2 provided a^5 - a - 1 = 0)", "x", "with a <= 0 and a^5 - a - 1 != 0: F has no value | with a <= 0 and a^5 - a - 1 = 0: nothing is shown, as it is not shown for which numbers this holds")]
    // F is no answer at x = 0, as it jumps there. The claims about x < 0 and about x >= 0 are both true.
    [InlineData("piecewise(x^2/2 provided a > 0, piecewise(x^2/2 provided x < 0, x^2/2 + 1))", "x", "with a <= 0: nothing is shown, as the condition x < 0 is about x")]
    [InlineData("x^2/2 + 0 * ln(x) provided a > 0", "x provided a > 0", "with a > 0: x < 0: 0 * ln(x) can be a real number though a part of it is not real | with a > 0: x = 0: 0 * ln(x) can be a real number though a part of it is infinite | with a > 0: x = 0, a = 1, and perhaps others: f has a value there, and F or its derivative by the rules has none")]
    // The parts in which F has no value and f has one.
    [InlineData("piecewise(x * (a - b)/(a - b) provided a > 1, x)", "1", "with a > 1: a = b: F has no value")]
    [InlineData("e^((a + 1) * x + b * x)/(a + 1 + b)", "e^((a + 1) * x) * e^(b * x)", "a = -b - 1: F has no value")]
    [InlineData("2 * sqrt((a - b) * x + b)/(a - b)", "1/sqrt((a - b) * x + b)", "a = b: F has no value")]
    [InlineData("e^(x/a) * e^(x/b)/(1/a + 1/b)", "e^(x/a) * e^(x/b)", "a = -b: F has no value")]
    [InlineData("x * (a * b - 2)/(a * b - 2) + 0/(c^5 - c - 1) provided a^2 = 2 and b^2 = 2", "1 provided a^2 = 2 and b^2 = 2", "with a = -sqrt(2) and b = -sqrt(2): F has no value | with a = sqrt(2) and b = sqrt(2): F has no value | with a^2 - 2 = 0 and b^2 - 2 = 0: c^5 - c - 1 = 0: F has no value")]
    // Where f has no value either, there is nothing to name. But the check finds no x, and says so.
    [InlineData("x provided a^2 = 2 and b^2 = 2", "(a * b - 2)/(a * b - 2) provided a^2 = 2 and b^2 = 2", "with a = -sqrt(2) and b = -sqrt(2): nothing is shown, as no x was found for which all of it has a value | with a = sqrt(2) and b = sqrt(2): nothing is shown, as no x was found for which all of it has a value")]
    // This is said once.
    [InlineData("x * (a * b - 2)/(a * b - 2) provided a^2 = 2 and b^2 = 2", "1 provided a^2 = 2 and b^2 = 2", "with a = -sqrt(2) and b = -sqrt(2): F has no value | with a = sqrt(2) and b = sqrt(2): F has no value")]
    [InlineData("x * (a * b - 7)/(a * b - 7)", "1", "a*b - 7 = 0: F has no value")]
    [InlineData("x * (a^2 - 7)/(a^2 - 7) provided a > 0", "1 provided a > 0", "with a > 0: a^2 - 7 = 0: F has no value")]
    [InlineData("x * (a^2 * b - a^2)/(a^2 * b - a^2) provided a > 0", "1 provided a > 0", "with a > 0: b = 1: F has no value")]
    [InlineData("ln(x - a)", "1/(x - a)", "x < 0, a = 0; x < 0, a > 0; x = 0, a > 0: F has no real value | x < a: F has no value")]
    [InlineData("x + ln(a - 1)", "1", "x < 0, a < 0; x < 0, a = 0; x = 0, a < 0; and 3 more parts: F has no real value | a <= 1: F has no value")]
    [InlineData("2/3 * (x - a) * sqrt(x - a)", "sqrt(x - a)", "x < 0, a < 0; x > 0, a > 0: 2/3 * (x - a) * sqrt(x - a) can be a real number though a part of it is not real | x = a: the derivative of F by the rules has no value")]
    // Not a < -2, as f has no value there either.
    [InlineData("sqrt(4 - a^2) * x^2/2 provided a < 1", "sqrt(4 - a^2) * x provided a < 1", "with a < 1: x = 0, a < 0; x = 0, a > 0: sqrt(4 - a ^ 2) * x ^ 2 can be a real number though a part of it is not real | with a < 1: a = -2: the derivative of F by the rules has no value")]
    // 2^3 - 8 - 10^(-400) is close to 0, and not 0.
    [InlineData("x + 0/(2^x - 8 - 10^(-400)) + 0/(x - 5)", "1", "x = 5: F has no value")]
    // No polynomial is 0 in the next two. So these are found by trying numbers, and 6 is the first above 5.
    // For a = -2 it would be x = 5, and that is not tried.
    [InlineData("x + 0/(2^(x + a) - 8) provided a^2 = 4", "1 provided a^2 = 4", "with a^2 - 4 = 0: x = 1, and perhaps others: f has a value there, and F or its derivative by the rules has none")]
    // Its derivative has none there either, and that is not named again.
    [InlineData("x + 0/sqrt(a - 1) provided a >= 1", "1 provided a >= 1", "with a >= 1: a = 1: F has no value")]
    [InlineData("x + 0/(2^x - 8)", "1", "x = 3, and perhaps others: f has a value there, and F or its derivative by the rules has none")]
    [InlineData("piecewise(x * (abs(a) - 6)/(abs(a) - 6) provided a > 5, x)", "1", "with a > 5: x = -3, a = 6, and perhaps others: f has a value there, and F or its derivative by the rules has none")]
    public void ProvedInPart(string F, string f, string leftOut) => Assert.Equal((CheckStatus.ProvedInPart, leftOut), (Antiderivative(F, f).Status, string.Join(" | ", Antiderivative(F, f).LeftOut)));

    [Theory]
    // For a = 0 it is x, and not 0.
    [InlineData("piecewise(0 provided a = 0, e^(a * x)/a)", "e^(a * x)", "with a = 0 for which F = 0", "for x = 2 f is larger")]
    // Each is right for the numbers of the other one.
    [InlineData("piecewise(x^2/2 provided a > 0, -x^2/2 provided a <= 0)", "abs(a) * x/(-a)", "with a > 0 for which", "for x = 2, a = 2 F' is larger")]
    // It is right for a > 5 only.
    [InlineData("x^2/2 provided a > 3", "piecewise(x provided a > 5, 2 * x)", "with a > 3 and a <= 5", " f is larger")]
    public void Refuted(string F, string f, string claim, string reason)
    {
        var result = Antiderivative(F, f);
        Assert.Equal(CheckStatus.Refuted, result.Status);
        Assert.Contains(claim, result.Claim);
        Assert.EndsWith(reason, result.Reason);
    }

    /// <summary>A claim about no numbers is true, and says nothing.</summary>
    [Theory]
    [InlineData("x^2 provided a^2 < 0", NoNumbers)]
    [InlineData("x^2 provided a > 1 and a < 0", NoNumbers)]
    [InlineData("piecewise(x^2 provided a > 0 and -2 * a > 0)", NoNumbers)]
    // This is not shown to be so, and the kernel finds no example.
    [InlineData("x^2 provided a > 2 and a < 1", "no numbers for the letters were found for which the conditions hold, so the claim may be about nothing")]
    [InlineData("x^2 provided a > b and b > c and c > a", "no numbers for the letters were found for which the conditions hold, so the claim may be about nothing")]
    [InlineData("x^2/2 provided a^2 = 2 and a * b = 1", "it is not shown for which numbers this holds")]
    [InlineData("piecewise(x^2/2 provided x > 0, x^2/2)", "the condition x > 0 is about x")]
    [InlineData("piecewise(x^2/2 provided 0/x = 0, x^2/2)", "the condition 0 / x = 0 is about x")]
    [InlineData("sin(x) provided sin(a) > 0", "without the condition sin(a) > 0 it is false: for x = 2, a = 2 f is larger")]
    public void NotChecked(string F, string reason) => Assert.Equal((CheckStatus.NotChecked, reason), (Antiderivative(F, "x").Status, Antiderivative(F, "x").Reason));

    /// <summary>For two sides a condition can be about any letter.</summary>
    [Theory]
    [InlineData("a/a", "1 provided not a = 0", CheckStatus.Proved, "")]
    [InlineData("abs(x)", "piecewise(x provided x >= 0, -x)", CheckStatus.Proved, "")]
    [InlineData("(x^2 - a^2)/(x + a)", "x - a provided not a + x = 0", CheckStatus.Proved, "")]
    [InlineData("a/a", "1", CheckStatus.ProvedInPart, "x = 0: the left side has no real value | x = 0, and perhaps others: the right side has a value there, and the left side has none")]
    [InlineData("x provided a > 0", "x provided b > 0", CheckStatus.ProvedInPart, "with a > 0 and b <= 0: the right side has no value | with a <= 0 and b > 0: the left side has no value")]
    [InlineData("piecewise(1/a provided a = 0, x)", "x", CheckStatus.ProvedInPart, "with a = 0: the left side has no value")]
    [InlineData("piecewise(1/a provided a = 0, x)", "piecewise(ln(a) provided a = 0, x)", CheckStatus.Proved, "")]
    // For a < 0 the engine has -1 for sqrt(-1)^2, and the term has no value. The claim says x for a here.
    [InlineData("(sqrt(a)^2 - 5)/(a - 5) provided a < 5", "1 provided a < 5", CheckStatus.ProvedInPart, "with x < 5: x < 0: (sqrt(x)) ^ 2 can be a real number though a part of it is not real | with x < 5: x = -1, and perhaps others: the right side has a value there, and the left side has none")]
    [InlineData("tan(x) * cos(x)", "sin(x) provided not cos(x) = 0", CheckStatus.ProvedInPart, "whether the condition not cos(x) = 0 is right")]
    [InlineData("1 provided a^2 = 2 and b^2 = 3", "1", CheckStatus.ProvedInPart, "with x^2 - 2 != 0: the left side has no value | with x^2 - 2 = 0 and b^2 - 3 != 0: the left side has no value")]
    // The second condition follows from the first one.
    [InlineData("1 provided a^2 = 2 and a^3 = 2 * a", "1", CheckStatus.ProvedInPart, "with x^2 - 2 != 0: the left side has no value")]
    [InlineData("(a - b)/(a - b)", "(a - c)/(a - c)", CheckStatus.ProvedInPart, "x = 0, b < 0, c = 0; x = 0, b > 0, c = 0: the right side has no real value | x = 0, b = 0, c < 0; x = 0, b = 0, c > 0: the left side has no real value | x = b: the left side has no value | x = c: the right side has no value")]
    [InlineData("(a - b)/(a - b)", "(b - a)/(b - a)", CheckStatus.Proved, "")]
    [InlineData("a/(b - b)", "1", CheckStatus.NotChecked, "x < 0, b = 0; x = 0, b = 0; x > 0, b = 0: the left side has no real value | the left side has no value")]
    [InlineData("a + 1/(2 - 2)", "1", CheckStatus.NotChecked, "the left side has no value")]
    [InlineData("1 provided a^2 = 2 and b^2 = 2", "(a * b - 2)/(a * b - 2) provided a^2 = 2 and b^2 = 2", CheckStatus.ProvedInPart, "with x = -sqrt(2) and b = -sqrt(2): the right side has no value | with x = sqrt(2) and b = sqrt(2): the right side has no value")]
    [InlineData("(a * b - 2)/(a * b - 2) provided a^2 = 2 and b^2 = 2", "(2 - a * b)/(2 - a * b) provided a^2 = 2 and b^2 = 2", CheckStatus.ProvedInPart, "with x = -sqrt(2) and b = -sqrt(2): nothing is shown, as no x was found for which all of it has a value | with x = sqrt(2) and b = sqrt(2): nothing is shown, as no x was found for which all of it has a value")]
    // (a b - 1)^2 is 0 only for a b = 1.
    [InlineData("0/((a * b - 1)^2) provided not a * b = 1", "0 provided not a * b = 1", CheckStatus.Proved, "")]
    [InlineData("0 * ln((a * b - 1)^2) provided not a * b = 1", "0 provided not a * b = 1", CheckStatus.Proved, "")]
    // a + 1 + b is 0 only for a = -1 and b = 0, and there the right side is 1/(0 + 0 cos(c)).
    [InlineData("(a + 1 + b)/((a + 1 + b) * (a + 1 + b * cos(c))) provided a = b - 1", "1/(a + 1 + b * cos(c)) provided a = b - 1", CheckStatus.Proved, "")]
    [InlineData("abs(x)", "piecewise(x provided x >= -1, -x)", CheckStatus.Refuted, "")]
    public void TwoSides(string left, string right, CheckStatus status, string leftOut)
    {
        var result = AnswerCheck.AreEqual(left, right);
        Assert.Equal((status, leftOut), (result.Status, string.Join(" | ", result.LeftOut)));
    }

    /// <summary>For a = 0 the condition 1/a > 0 has no value. So the case after it is about a below 0 only.</summary>
    [Fact]
    public void TheRestIsWithoutADivisionByZero()
        => Assert.Contains("; and for every real x, a with a < 0 for which", Antiderivative("piecewise(x^2/2 provided 1/a > 0, x^2/2)", "x").Claim);

    /// <summary>1/(a - 1) + 1/(a - 2) + ... has no value for a = 1, a = 2, and so on.</summary>
    [Fact]
    public void ManyPartsWithoutAValue()
    {
        var F = $"x + 0 * ({string.Join(" + ", Enumerable.Range(1, Holes.Most + 1).Select(k => $"1/(a - {k})"))})";
        var result = Antiderivative(F, "1");
        Assert.Equal((CheckStatus.ProvedInPart, Holes.Most + 2), (result.Status, result.LeftOut.Count));
        // The last one is found by trying numbers.
        Assert.StartsWith("x = 0, a = 1, and perhaps others", result.LeftOut[^1]);
        Assert.Contains($"F has more than {Holes.Most} parts that can have no value, and not all of them were looked at", result.LeftOut);
    }

    /// <summary>The work is counted for all cases together, and here it is used up before the last one. So a = -1 is not found there. The claims are proved all the same.</summary>
    [Fact]
    public void TooMuchWorkToFindWhereItHasNoValue()
    {
        const string Letters = "abcdfg";
        var first = $"a + {string.Join(" + ", Letters.SelectMany(p => Letters.Where(q => q > p).Select(q => $"0/({p} - {q})")))}";
        var result = AnswerCheck.AreEqual($"piecewise({first} provided a * b * c * d * f * g > 3, {first} provided a * b * c * d * f * g > 2, {first} provided a * b * c * d * f * g > 1, a + 0/(a + 1))", "a");
        Assert.Equal(CheckStatus.ProvedInPart, result.Status);
        Assert.Contains("not all places without a value were looked at", result.LeftOut);
        Assert.DoesNotContain(result.LeftOut, part => part.EndsWith("x = -1: the left side has no value", StringComparison.Ordinal));
        Assert.Contains(" b*c*d*f*g*x - 1 <= 0 for which both sides have a value: x + 0/(x + 1) = x", result.Claim);
        // This is too long to be written as a polynomial. Then no wrong place is named.
        Assert.Equal("not all places without a value were looked at", Assert.Single(Antiderivative("x + 0/((a + b + c + d + g + h + k + m)^16 + 1)", "1").LeftOut));
    }

    /// <summary>Each condition is that two letters are above 0. It fails in two ways, so the number of parts is doubled each time.</summary>
    [Fact]
    public void TooManyParts()
    {
        var result = Antiderivative("piecewise(x^2/2 provided a > 0 and b > 0, x^2/2 provided c > 0 and d > 0, x^2/2 provided g > 0 and h > 0, x^2/2 provided k > 0 and m > 0, x^2/2 provided n > 0 and p > 0, x^3)", "x");
        Assert.Equal((CheckStatus.ProvedInPart, "nothing is shown, as it has more than 16 parts"), (result.Status, Assert.Single(result.LeftOut)));
    }

    /// <summary>The numbers in the reason are those of the claim, also if a condition says what x is.</summary>
    [Theory]
    [InlineData("x^2", "piecewise(1 provided x = 0, x^2)", "for x = 0 for which both sides have a value: 0*0 = 1", "for x = 0 the right side is larger")]
    [InlineData("x * a", "piecewise(x * a + 1 provided x = a^2, x * a)", "with x = a^2 for which both sides have a value: a*a*a = a*a*a + 1", "for x = 4, a = 2 the right side is larger")]
    [InlineData("x", "piecewise(x + 1 provided x = b^3 and b = a^2 - 2, x)", "with x = b^3 and b = a^2 - 2 for which both sides have a value: (-2 + a*a)*(-2 + a*a)*(-2 + a*a) = (-2 + a*a)*(-2 + a*a)*(-2 + a*a) + 1", "for x = 8, a = 2 the right side is larger")]
    [InlineData("x", "piecewise(x + 1 provided x^2 = 2, x)", "for x = -sqrt(2) for which both sides have a value: -sqrt(2) = -sqrt(2) + 1", "for x = -sqrt(2) the right side is larger")]
    [InlineData("x", "piecewise(x + 1 provided x^2 - 2 * a^2 * x + a^4 = 2, x)", "for every real a with x = a^2 - sqrt(2) for which both sides have a value: a*a - sqrt(2) = a*a - sqrt(2) + 1", "for x = 2*2 - sqrt(2), a = 2 the right side is larger")]
    // For b = 1/2 x + 4 it is x <= -1 or 0 <= x <= 1.
    [InlineData("x provided 2 * b = x + 8", "sqrt(x) * sqrt(b) provided x^3 - x <= 0", "with x^3 - x <= 0 and b = 1/2*x + 4 for which both sides have a value: x = sqrt(x)*sqrt(4 + 1/2*x)", "for x = 1/2 the right side is larger")]
    [InlineData("x * a", "piecewise(x^2 + 1 provided a = 3, x * a)", "with a = 3 for which both sides have a value: x*3 = x*x + 1", "for x = 2 the left side is larger")]
    public void TheReasonOfARefutation(string left, string right, string claim, string reason)
    {
        var result = AnswerCheck.AreEqual(left, right);
        Assert.Equal((CheckStatus.Refuted, reason), (result.Status, result.Reason));
        Assert.EndsWith(claim, result.Claim);
    }

    /// <summary>The user's x is a letter here, and t is the x of the kernel. So the condition is about a letter.</summary>
    [Fact]
    public void ALetterThatIsCalledX()
    {
        var result = AnswerCheck.IsAntiderivative("e^(x * t)/x provided not x = 0", "e^(x * t)", "t");
        Assert.Equal((CheckStatus.ProvedInPart, "with a = 0: F has no value"), (result.Status, Assert.Single(result.LeftOut)));
        Assert.Equal("for every real x, a with a != 0 for which F = exp(a*x)/a, its derivative F' by the rules and f = exp(a*x) have a value: F' = f. Here x stands for t, a stands for x", result.Claim);
        Assert.Equal("the condition t > 0 is about t", AnswerCheck.IsAntiderivative("piecewise(t provided t > 0, t)", "1", "t").Reason);
    }

    /// <summary>Random cases, compared with what is known about each of them. What is known does not come from the engine or the kernel.</summary>
    [Fact]
    public void RandomCases()
    {
        // Whether it is an antiderivative of 1/(x^2 + a), or has no value.
        (string Text, Func<Rational, bool?> IsRight)[] answers =
            [(OfRootOfA, a => a > 0 ? true : null), ("-1/x", a => a.IsZero), (OfRootOfMinusA, a => a < 0 ? true : null), ("x", _ => false), ($"({OfRootOfA} provided a > 1)", a => a > 1 ? true : null)];
        (string Text, Func<Rational, Rational, bool?> Holds)[] conditions =
        [
            ("a > 0", (a, _) => a > 0), ("a >= 0", (a, _) => a >= 0), ("a = 0", (a, _) => a.IsZero), ("a < 0", (a, _) => a < 0), ("not a > 0", (a, _) => a <= 0), ("not a = 0", (a, _) => !a.IsZero), ("a^2 <= 0", (a, _) => a.IsZero),
            ("-3 * a^3 > 0", (a, _) => a < 0), ("a^2 + 1 < 0", (_, _) => false), ("a^2 + b^2 >= 0", (_, _) => true), ("a * b = 0", (a, b) => a.IsZero || b.IsZero), ("a > b", (a, b) => a > b), ("b >= 0", (_, b) => b >= 0), ("a^2 = 4", (a, _) => a * a == 4),
            ("a^2 + b^2 = 2 * a * b", (a, b) => a == b), ("a > 0 and b < 0", (a, b) => a > 0 && b < 0), ("1/a > 0", (a, _) => a.IsZero ? null : a > 0), ("not 1/b < 1", (_, b) => b.IsZero ? null : 1 / b >= 1), ("a^2 < 4", (a, _) => a * a < 4), ("x > a", (_, _) => null)
        ];
        Rational[] numbers = [-5, -2, -1, new(-1, 2), 0, new(1, 2), 1, 2, 5];
        var (random, count) = (new Random(1), new Dictionary<CheckStatus, int>());
        for (var run = 0; run < 600; run++)
        {
            // The conditions at the start are more often right ones.
            var cases = Enumerable.Range(0, random.Next(1, 5)).Select(_ => random.Next(3) switch
            {
                0 => (answers[random.Next(answers.Length)], conditions[random.Next(conditions.Length)]),
                1 => (answers[0], conditions[0]),
                _ => random.Next(2) == 0 ? (answers[1], conditions[2]) : (answers[2], conditions[3])
            }).ToList();
            var F = $"piecewise({string.Join(", ", cases.Select(one => $"{one.Item1.Text} provided {one.Item2.Text}"))})";
            var result = Antiderivative(F, "1/(x^2 + a)");
            // The first case whose condition holds. Without a number b in the claim it can be any.
            var at = numbers.SelectMany(a => numbers.Select(b => (a, b))).Select(point => cases.FirstOrDefault(one => one.Item2.Holds(point.a, point.b) is true) is { Item1.IsRight: { } isRight } ? isRight(point.a) : null).ToList();
            // f has a value for each of them.
            if (result.Status == CheckStatus.Proved) Assert.True(at.All(isRight => isRight is true), $"{F}: {result}");
            if (result.Status == CheckStatus.Refuted) Assert.True(at.Contains(false), $"{F}: {result}");
            // If all of it is right, it is proved, but for conditions without a value and those about x.
            if (at.All(isRight => isRight is true) && !F.Contains("1/a >") && !F.Contains("1/b <") && !F.Contains("x > a")) Assert.True(result.Status == CheckStatus.Proved, $"{F}: {result}");
            count[result.Status] = count.GetValueOrDefault(result.Status) + 1;
        }
        Assert.True(count[CheckStatus.Proved] > 30 && count[CheckStatus.Refuted] > 100 && count[CheckStatus.ProvedInPart] > 100, string.Join(", ", count));
    }

    /// <summary>The kernel has a letter for 46 of them. The condition is looked at first, and has more.</summary>
    [Fact]
    public void TooManyVariablesInACondition()
    {
        var F = $"x provided {string.Join(" + ", Enumerable.Range(1, 60).Select(k => $"y_{k}"))} > 0";
        foreach (var result in new[] { AnswerCheck.IsAntiderivative(F, 1, "x"), AnswerCheck.AreEqual(F, "x") })
            Assert.Equal((CheckStatus.NotChecked, "it has too many variables"), (result.Status, result.Reason));
    }
}
