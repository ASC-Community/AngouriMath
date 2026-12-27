//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Checking.Tests;

/// <summary>Integrals from a to b with letters in the integrand, in the ends or in the answer.</summary>
public class IntegralsWithLettersTest
{
    private static Checked Check(string f, string from, string to, string value, string x = "x")
    {
        using var overTheReals = MathS.Settings.Codomain.Set(Domain.Real);
        return AnswerCheck.IsDefiniteIntegral(f, x, from, to, value);
    }

    private static string LeftOut(Checked result) => string.Join(" | ", result.LeftOut);

    [Theory]
    [InlineData("a * x", "0", "1", "a/2")]
    [InlineData("x", "a", "b", "b^2/2 - a^2/2")]
    // The larger end can be the first one: this holds for all a.
    [InlineData("x^2", "a", "0", "-a^3/3")]
    [InlineData("a^2 + 1", "3", "1", "-2 * a^2 - 2")]
    [InlineData("sin(x + a)", "0", "b", "cos(a) - cos(a + b)")]
    [InlineData("e^(x + a)", "0", "1", "e^(a + 1) - e^a")]
    [InlineData("2 * x/(x^2 + a^2 + 1)", "0", "b", "ln(b^2 + a^2 + 1) - ln(a^2 + 1)")]
    // In cases, and with a value for each letter in one of them.
    [InlineData("a * x", "0", "1", "piecewise(a/2 provided a > 0, 0 provided a = 0, a/2 provided a < 0)")]
    [InlineData("e^(a * x)", "0", "1", "piecewise((e^a - 1)/a provided not a = 0, 1 provided a = 0)")]
    [InlineData("e^(a * x)", "0", "1", "piecewise(1 provided a = 0, (e^a - 1)/a)")]
    [InlineData("a * x + b", "0", "1", "piecewise(a/2 + b provided a > b or b > 3, b + a/2)")]
    // For a = 1 the engine has sgn(0) * 0.
    [InlineData("abs(x - 1)", "0", "a", "sgn(a - 1) * (a - 1)^2/2 + 1/2")]
    // With a = 0 the answer has no value, and 1/x^2 has no integral.
    [InlineData("1/(x^2 + a^2)", "0", "1", "arctan(1/a)/a")]
    // This x is not the one of f.
    [InlineData("x", "0", "x", "x^2/2")]
    [InlineData("a * x", "x", "x^2", "a * (x^4 - x^2)/2")]
    public void AreProvedForAllNumbers(string f, string from, string to, string value)
        => Assert.Equal((CheckStatus.Proved, "", ""), Check(f, from, to, value) is var result ? (result.Status, LeftOut(result), result.Reason) : default);

    [Theory]
    [InlineData("a * x", "0", "1", "1/2", "for a = ")]
    [InlineData("x", "a", "1", "1/2", "for a = ")]
    [InlineData("x", "0", "1", "a", "for a = ")]
    // Right only for a = b, and only for a below b.
    [InlineData("1", "a", "b", "0", "the integral is")]
    [InlineData("1", "a", "b", "abs(b - a)", "the answer is larger")]
    // One of the cases is wrong, and in the last one for one number only.
    [InlineData("a * x", "0", "1", "piecewise(a/2 provided a > 0, a/3 provided a < 0, 0)", "the answer is larger")]
    [InlineData("a * x", "0", "1", "piecewise(1 provided a = 1, a/2)", "that is smaller")]
    [InlineData("a * x", "0", "1", "piecewise(a provided a = 0, a/2 provided a > 3, a/2 provided a < 3, 7)", "")]
    // The first case that holds is the one that counts.
    [InlineData("a * x", "0", "1", "piecewise(a provided a > 1, a/2 provided a > 0, a/2)", "the answer is larger")]
    // There is no integral if c is between the ends, but the answer has a value.
    [InlineData("1/(x - c)^2", "0", "1", "1/(0 - c) - 1/(1 - c)", "it grows without limit next to x = 1/2")]
    [InlineData("1/(x - c)", "0", "1", "ln(abs(1 - c)) - ln(abs(c))", "it grows without limit next to x = 1/2")]
    public void AreRefuted(string f, string from, string to, string value, string reason)
    {
        var result = Check(f, from, to, value);
        Assert.Equal(CheckStatus.Refuted, result.Status);
        Assert.Contains(reason, result.Reason);
        // Here the numbers are in the claim: "for every real a with ..." or "with a = 1".
        Assert.Matches("^(for every real [a-c]|with [a-c] = )", result.Claim);
    }

    /// <summary>Each place that is not a part of the claim is named.</summary>
    [Theory]
    [InlineData("e^(a * x)", "0", "1", "(e^a - 1)/a", "with a = 0: the answer has no real value, and there is an integral")]
    [InlineData("a * x", "0", "1", "a/2 provided a > 0", "with a <= 0: the answer has no value. Whether there is an integral is not shown")]
    [InlineData("a * x", "0", "1", "a^2/(2 * a)", "with a = 0: the answer has no real value, and there is an integral")]
    [InlineData("cos(a * x) * a", "0", "b", "sin(a * b)", "with b > 0 and a = 0; with b < 0 and a = 0: ")]
    [InlineData("x^n", "1", "2", "(2^(n + 1) - 1)/(n + 1)", "with n = -1: the answer has no real value, and there is an integral")]
    [InlineData("1/x", "a", "b", "ln(abs(b)) - ln(abs(a)) provided a * b > 0", "with a*b <= 0: the answer has no value. Whether there is an integral is not shown")]
    // The cases of a part of the answer, one that is not read, and one that is not solved.
    [InlineData("a * x", "0", "1", "(a/2 provided a > 0) + 0", "with a <= 0: the answer has no value. Whether there is an integral is not shown")]
    [InlineData("a * x", "0", "1", "a/2 provided not (a > 0 or b > 0)", "with a > 0; with a <= 0 and b > 0: the answer has no value. Whether there is an integral is not shown")]
    [InlineData("a * x", "0", "1", "piecewise(a/2 provided a > 0, a/2 provided sin(a) > 0, a/2)", "with a <= 0: the condition sin(a) > 0 does not compare two polynomials")]
    [InlineData("a * x", "0", "1", "piecewise(a/2 provided a^3 + 2 * a = 5, a/2)", "with a^3 + 2*a - 5 = 0: it is not shown for which numbers this holds")]
    // For a < 0 the engine has a value for a power of a, and for ln(a) too. But these are not real.
    [InlineData("a^x", "0", "1", "(a - 1)/ln(a)", "with a = 1: the answer has no real value, and there is an integral | with a <= 0: only the engine can have a value for the answer")]
    [InlineData("1/(x + a)", "0", "1", "ln(1 + a) - ln(a)", "with a <= 0: only the engine can have a value for the answer")]
    // With one number for each letter too. The engine has the values 0, 1/2 and -4 for the first three, and none for the other two.
    [InlineData("a * x", "0", "1", "piecewise(sqrt(a) * sqrt(a)/2 + 1 provided a = -2, a/2)", "with a = -2: only the engine can have a value for the answer")]
    [InlineData("a * x", "0", "1", "piecewise(ln(a)/ln(a)/2 provided a = -7, a/2)", "with a = -7: only the engine can have a value for the answer")]
    [InlineData("a * x", "0", "1", "piecewise((a - 1)^(1/3) * 2 provided a = -7, a/2)", "with a = -7: only the engine can have a value for the answer")]
    [InlineData("a * x", "0", "1", "piecewise(sqrt(a) provided a = -7, a/2)", "with a = -7: the answer has no value. Whether there is an integral is not shown")]
    [InlineData("a * x", "0", "1", "piecewise(1/(a + 7) provided a = -7, a/2)", "with a = -7: the answer has no real value, and there is an integral")]
    // The answer is infinite without being written so.
    [InlineData("1/(x + c)", "0", "3", "ln(3 + c) - ln(c) provided c >= 0", "with c = 0: the answer is infinity, and this is not shown: whether the rest of it has a real value or goes to this infinity too")]
    // It is not known whether these have a value for c = 0. One of the conditions is about 1/0 there.
    [InlineData("1/(x + c)", "0", "3", "((ln(3 + c) - ln(c)) provided c >= 0) provided abs(1/c) > 0", "with c > 0: it is not shown whether the condition abs(1 / c) > 0 is right | with c = 0: without its condition the answer is infinity, and this is not shown: ")]
    [InlineData("1/(x + c)", "0", "3", "piecewise(((ln(3 + c) - ln(c)) provided (c provided not c = 0) >= 0) provided c = 0, ln(3 + c) - ln(c))", "with c = 0: without its condition the answer is infinity, and this is not shown: ")]
    // Only the kernel divides by 0 here, for sgn(b - |b|). The engine has 0 for it.
    [InlineData("abs(b - x)", "-1", "abs(b)", "sgn(b - abs(b)) * (b - abs(b))^2/(-2) - sgn(b + 1) * (b + 1)^2/(-2)", "with b > 0: the kernel is asked about a term with a division by 0. It reads sgn(0) as 0/0")]
    // An end has no value for a = 0.
    [InlineData("0 * x", "0", "1/a", "0", "with a = 0: ")]
    // Only the ends of the integral say where to cut.
    [InlineData("(x - c)/(x - c)", "0", "1", "1", "with c > 0 and c < 1: the integrand has no value")]
    [InlineData("sgn(x - c)", "0", "1", "abs(1 - c) - abs(c)", "with c > 0 and c < 1: ")]
    public void PlacesAreNamed(string f, string from, string to, string value, string leftOut)
    {
        var result = Check(f, from, to, value);
        Assert.Equal(CheckStatus.ProvedInPart, result.Status);
        Assert.StartsWith(leftOut, LeftOut(result));
    }

    /// <summary>These have no value for a = 0 or a = b, and a shorter form of them has one: a^2 for 1/(1/a^2), and 1 for 1 + 0 (1/a). The kernel is asked about the terms as they are.</summary>
    [Theory]
    [InlineData("a^2", "0", "1", "sqrt(1/a^(-4))")]
    [InlineData("a^2", "0", "1", "abs(1/(1/a^2))")]
    [InlineData("a^2", "0", "1", "abs((a^(-1))^(-2))")]
    [InlineData("1", "0", "1", "abs(1 + 0 * (1/a))")]
    [InlineData("1", "0", "1", "abs(1 + 0 * ln(a))")]
    [InlineData("1", "0", "1", "sqrt((1 + 0 * ln(a))^2)")]
    [InlineData("1", "0", "1", "abs(1 + 0 * (1/(a - b)))")]
    [InlineData("abs(1 + 0 * (1/a))", "0", "1", "1")]
    [InlineData("abs(1/(1/a^2))", "0", "1", "a^2")]
    [InlineData("x", "0", "abs(1/(1/a^2))", "a^4/2")]
    [InlineData("x", "abs(1 + 0 * (1/a))", "2", "3/2")]
    public void TheKernelIsAskedAboutTheTermsAsTheyAre(string f, string from, string to, string value)
    {
        var result = Check(f, from, to, value);
        Assert.NotEqual(CheckStatus.Proved, result.Status);
        Assert.NotEqual("", LeftOut(result));
        if (result.Status == CheckStatus.ProvedInPart) Assert.Matches(@"with a <?= (0|b)\b", LeftOut(result));
        // An answer without a value is never called wrong.
        Assert.NotEqual(CheckStatus.Refuted, result.Status);
    }

    [Fact]
    public void AsARoot() => Assert.Equal("with a = 0: the answer has no real value, and there is an integral | with a < 0: the answer has no value. Whether there is an integral is not shown", LeftOut(Check("abs(a)", "0", "1", "abs(1/(1/a)) provided a >= 0")));

    /// <summary>An infinite answer says that the integral goes there. It is wrong if there is a number, or if a part of the integral goes to the other infinity.</summary>
    [Theory]
    [InlineData("a * x", "+oo provided a > 0", "with a = [^:]*: the integral of [^ ]* from 0 to 1 is infinity$", "there is one: the integral is F.b. - F.a., and that is larger than 0")]
    [InlineData("a/x", "+oo", "with a = -[^:]*: the integral of [^ ]* from 0 to 1 is infinity$", "a part of it goes to -infinity")]
    public void AnInfiniteAnswerCanBeRefuted(string f, string value, string claim, string reason)
    {
        var result = Check(f, "0", "1", value);
        Assert.Equal(CheckStatus.Refuted, result.Status);
        Assert.Matches(claim, result.Claim);
        Assert.Matches(reason, result.Reason);
    }

    /// <summary>These are 2^60 conditions if each "or" becomes two. That would take all memory.</summary>
    [Fact]
    public void ManyAlternatives()
    {
        var result = Check("a * x", "0", "1", $"a/2 provided {string.Join(" and ", Enumerable.Range(0, 60).Select(k => $"(a > {k} or b > {k})"))}");
        Assert.Equal((CheckStatus.ProvedInPart, "for every real a, b: the integral of a*x from 0 to 1 is a/2"), (result.Status, result.Claim));
        Assert.StartsWith("it is not shown whether the condition ", LeftOut(result));
    }

    /// <summary>What the kernel cannot do with letters is not proved, and is not refuted. Some of these answers are right.</summary>
    [Theory]
    [InlineData("e^(-a * x)", "0", "+oo", "1/a provided a > 0", "the kernel does not know integrals with letters up to infinity")]
    [InlineData("ln(x)", "0", "a", "a * ln(a) - a", "the kernel knows no limits with letters. For some numbers it is right")]
    // Too many places.
    [InlineData("x/(x^2 + c)", "a", "2", "1/2 * ln(abs(2^2 + c)) - 1/2 * ln(abs(a^2 + c)) provided (-c < 0 or (a - sqrt(-c)) * (2 - sqrt(-c)) >= 0) and (-c < 0 or (a + sqrt(-c)) * (2 + sqrt(-c)) >= 0)", "the work for one check is used up")]
    [InlineData("1/(c * x + n)", "-1", "c", "ln(abs(c * c + n))/c - ln(abs(c * (-1) + n))/c provided (c * (-1) + n) * (c^2 + n) >= 0", "not all places were looked at")]
    [InlineData("a * x mod 1", "0", "1", "a/2", "Modf has no counterpart in the kernel")]
    [InlineData("a * x", "0", "1", "integral(a * x, x, 0, 1)", "the answer is still an integral")]
    [InlineData("a * x", "0", "1", "a/2 provided sin(a) > 0", "whether the condition sin(a) > 0 is right")]
    public void NothingIsSaidWithoutAProof(string f, string from, string to, string value, string why)
    {
        var result = Check(f, from, to, value);
        Assert.NotEqual(CheckStatus.Proved, result.Status);
        Assert.NotEqual(CheckStatus.Refuted, result.Status);
        Assert.Contains(why, $"{result.Reason} | {LeftOut(result)}");
    }

    [Fact]
    public void NoNumberIsNoCheck() => Assert.Equal((CheckStatus.NotChecked, "Floorf has no counterpart in the kernel"), Check("a * x", "0", "1", "floor(a)") is var result ? (result.Status, result.Reason) : default);

    /// <summary>With a condition that is not read, a wrong value is not refuted: it can be that the condition never holds.</summary>
    [Fact]
    public void AConditionThatIsNotReadIsNotLeftAway()
        => Assert.Contains("without its condition the answer is wrong", LeftOut(Check("a * x", "0", "1", "a/3 provided sin(a) > 2")));

    /// <summary>The letters of the kernel are explained.</summary>
    [Fact]
    public void AnotherNameOfTheVariable()
    {
        var result = Check("t * x", "0", "1", "x/2", "t");
        Assert.Equal((CheckStatus.Proved, "for every real a: the integral of x*a from 0 to 1 is a/2. Here x stands for t, a stands for x"), (result.Status, result.Claim));
    }

    /// <summary>17 conditions of which one has to hold, and 2^5 of them. Each compares two polynomials, so that is not the reason.</summary>
    [Theory]
    [InlineData("a = 0 or a = 1 or a = 2 or a = 3 or a = 4 or a = 5 or a = 6 or a = 7 or a = 8 or a = 9 or a = 10 or a = 11 or a = 12 or a = 13 or a = 14 or a = 15 or a = 16")]
    [InlineData("(a > 0 or b > 0) and (a > 1 or b > 1) and (a > 2 or b > 2) and (a > 3 or b > 3) and (a > 4 or b > 4)")]
    public void TooManyAlternatives(string condition)
    {
        var result = Check("a * x", "0", "1", $"piecewise(a/2 provided {condition}, a/2)");
        Assert.Equal((CheckStatus.NotChecked, $"the condition {condition} is cut into more than 16 parts"), (result.Status, result.Reason));
    }

    /// <summary>An F that was given is only a help. It can have variables and conditions about variables that are nowhere else, and need not be right.</summary>
    [Theory]
    [InlineData("x^2 provided n > 0")]
    [InlineData("piecewise(a * x^2/2 provided n > 0, a * x^2/2)")]
    [InlineData("(a * x^2/2 provided n > 0) + C")]
    [InlineData("a * x^2/2 provided n > 0 or n < 0")]
    [InlineData("a * x^2/2 provided 1/n > a")]
    [InlineData("a * x^2/2 + n")]
    [InlineData("a * x^2/2 provided a > 0")]
    public void AnFWithOtherVariables(string F)
    {
        var result = AnswerCheck.IsDefiniteIntegral("a * x", "x", 0, 1, "a/2", F);
        Assert.Equal((CheckStatus.Proved, "for every real a: the integral of a*x from 0 to 1 is a/2"), (result.Status, result.Claim));
    }

    /// <summary>The x of the integral is another one than that of the ends. The name that it gets is not in the text, as the user did not write it.</summary>
    [Fact]
    public void AnXInTheEnds() => Assert.Equal("for every real a, b: the integral of a*x from 0 to b is a*(b*b)/2. Here b stands for x", Check("a * x", "0", "x", "a * x^2/2").Claim);

    /// <summary>What the engine answers, and how much of it is proved. Without a proof an answer can still be right.</summary>
    [Theory]
    [InlineData("a * x^2 + b", "x", "0", "2", CheckStatus.Proved)]
    [InlineData("(x - b) * (x - c)", "x", "b", "c", CheckStatus.Proved)]
    [InlineData("1/(k * x + 2)", "x", "0", "1", CheckStatus.ProvedInPart)]
    [InlineData("1/x", "x", "a", "b", CheckStatus.ProvedInPart)]
    [InlineData("1/(x^2 - k^2)", "x", "0", "3", CheckStatus.ProvedInPart)]
    [InlineData("abs(x - c)", "x", "-n", "n", CheckStatus.ProvedInPart)]
    [InlineData("1/(x^2 + m)", "x", "0", "3", CheckStatus.ProvedInPart)]
    [InlineData("e^(-n * x) * x^2", "x", "0", "+oo", CheckStatus.CheckedByNumbers)]
    public void AnswersOfTheEngine(string f, string x, string from, string to, CheckStatus status)
        => Assert.Equal(status, f.ToEntity().IntegrateChecked(x, from, to).Check!.Status);
}
