//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using Xunit.Abstractions;

namespace AngouriMath.Checking.Tests;

/// <summary>The solutions of equations that are not polynomials, over the real numbers.</summary>
public class SolutionsTest(ITestOutputHelper output)
{
    private static Checked Check(string equation, string answer)
    {
        using var overTheReals = MathS.Settings.Codomain.Set(Domain.Real);
        return AnswerCheck.AreAllRealRoots(equation, "x", answer);
    }

    [Theory]
    // p/q = c
    [InlineData("1/x = 2", "{ 1/2 }")]
    [InlineData("1/x + x = 5/2", "{ 1/2, 2 }")]
    [InlineData("x/x = x", "{ 1 }")]
    [InlineData("(x^2 - 1)/(x - 1) = 0", "{ -1 }")]
    [InlineData("x/(x - 2) = 2/(x - 2)", "{ }")]
    [InlineData("1/(x^2 + 1) = 0", "{ }")]
    [InlineData("1/x + 1/(x + 1) = 1", "{ (1 + sqrt(5))/2, (1 - sqrt(5))/2 }")]
    [InlineData("1/x = 10^30", "{ 10^(-30) }")]
    // |u| = v
    [InlineData("abs(x - 2) = 3", "{ -1, 5 }")]
    [InlineData("abs(x - 2) = -3", "{ }")]
    [InlineData("abs(x - 2) = x", "{ 1 }")]
    [InlineData("abs(x) + abs(x - 1) = 3", "{ -1, 2 }")]
    // sqrt(u) = v
    [InlineData("sqrt(x + 1) = 3", "{ 8 }")]
    [InlineData("sqrt(x + 1) = -3", "{ }")]
    [InlineData("sqrt(x + 1) = x - 1", "{ 3 }")]
    [InlineData("sqrt(x) + sqrt(x + 1) = 5", "{ 144/25 }")]
    [InlineData("sqrt(x + 1) - sqrt(x) = 0", "{ }")]
    [InlineData("sqrt(x - 1) + sqrt(1 - x) = 0", "{ 1 }")]
    [InlineData("sqrt(1 + sqrt(x)) = 2", "{ 9 }")]
    [InlineData("x + sqrt(x) = 6", "{ 4 }")]
    // ln, e^x and arctan
    [InlineData("ln(x) = 1", "{ e }")]
    [InlineData("ln(x) = 0", "{ 1 }")]
    [InlineData("log(10, x) = 3", "{ 1000 }")]
    [InlineData("3 * ln(2 * x - 1) + 1 = 7", "{ (e^2 + 1)/2 }")]
    [InlineData("ln(ln(x)) = 0", "{ e }")]
    [InlineData("ln(x) + pi = 0", "{ e^(-pi) }")]
    [InlineData("ln(x) = 2 * abs(ln(x)) - 1", "{ e, e^(-1/3) }")]
    [InlineData("arctan(x) = 1", "{ tan(1) }")]
    [InlineData("arctan(x) = 2", "{ }")]
    [InlineData("2/arctan(x) = 1", "{ }")]
    [InlineData("e^x = 5", "{ ln(5) }")]
    [InlineData("e^x = -5", "{ }")]
    [InlineData("2^x = 8", "{ 3 }")]
    [InlineData("e^(2 * x) - 3 * e^x + 2 = 0", "{ 0, ln(2) }")]
    [InlineData("4^x - 2^x = 2", "{ 1 }")]
    [InlineData("(1/2)^x - 2^x = 3/2", "{ -1 }")]
    [InlineData("e^(x/2) + e^(x/3) = 2", "{ 0 }")]
    [InlineData("e^(x/2) = 1 + 2 * e^(-x/2)", "{ 2 * ln(2) }")]
    [InlineData("2^x + 2^(-x) = 5/2", "{ 1, -1 }")]
    [InlineData("e^(x^2) = e", "{ 1, -1 }")]
    // Not with fractions
    [InlineData("x^2 = pi", "{ sqrt(pi), -sqrt(pi) }")]
    [InlineData("pi * x + 1 = e", "{ (e - 1)/pi }")]
    [InlineData("x/pi = 2", "{ 2 * pi }")]
    // Only what holds counts, and the same number twice is one.
    [InlineData("ln(x) = 1", "{ e provided 1 > 0, 7 provided 1 < 0 }")]
    [InlineData("1/x = 2", "{ 1/2, sqrt(1/4) }")]
    // Rounded
    [InlineData("ln(x) = 1", "{ 2.71828182845904523536028747135 }")]
    [InlineData("1/x^5 = 1 + 1/x", "{ 0.856674883854502874852324815311 }")]
    public void Proved(string equation, string answer)
    {
        var result = Check(equation, answer);
        Assert.Equal(("", CheckStatus.Proved), (result.Reason, result.Status));
        Assert.Empty(result.LeftOut);
        Assert.Contains(answer == "{ }" ? "has no real solutions" : "are exactly", result.Claim);
        if (answer == "{ }") return;
        // And without them there is one missing.
        result = Check(equation, "{ }");
        Assert.Equal(CheckStatus.Refuted, result.Status);
        Assert.EndsWith("is a solution too", result.Reason);
    }

    [Theory]
    // Each number is a solution. Whether there are others, only the engine says.
    [InlineData("x + ln(x) = 0", "{ 0.567143290409783872999968662210 }", "whether there are other solutions: it is not a polynomial equation for one function of x")]
    [InlineData("x^4 = 2^x", "{ 16 }", "whether there are other solutions: it is not a polynomial equation for one function of x")]
    [InlineData("sin(x) = 0", "{ 0, pi }", "whether there are other solutions: it is not a polynomial equation for one function of x")]
    [InlineData("x^0 = 1", "{ 5 }", "whether there are other solutions: each number can be a solution, as far as it is shown")]
    [InlineData("ln(e) = 1", "{ 5 }", "whether there are other solutions: x is not in it")]
    // The engine goes through complex numbers there, and can come back.
    [InlineData("ln(x) + ln(x + 1) = 0", "{ (-1 + sqrt(5))/2 }", "x < 0: ln(x) + ln(x + 1) can be a real number though a part of it is not real")]
    [InlineData("abs(ln(x)) = 1", "{ e, 1/e }", "x < 0: abs(ln(x)) can be a real number though a part of it is not real")]
    [InlineData("x^sqrt(2) = 3", "{ 3^(1/sqrt(2)) }", "x < 0: x ^ sqrt(2) can have a value for a base that is not above 0")]
    [InlineData("2/3 * ln(1/2 - x)^2 + 3 * ln(1/2 - x) + 3 = 0", "{ (e^(-3) - 1/2)/(-1), (e^(-3/2) - 1/2)/(-1) }", "x > 0: ln(1/2 - x) ^ 2 can be a real number")]
    [InlineData("log(10, 2 - 3 * x)^2 + log(10, 2 - 3 * x) = 2", "{ 199/300, -8/3 }", "x > 0: log(10, 2 - 3 * x) ^ 2 can be a real number")]
    // -3 is a solution for the engine: |1 + i sqrt(3)| is 2.
    [InlineData("abs(sqrt(x) + 1) - 2 = 0", "{ 1 }", "x < 0: abs(sqrt(x) + 1) can be a real number though a part of it is not real")]
    // 1/ln(0) is 0 there.
    [InlineData("1/ln(x) = 0", "{ }", "x = 0: 1 / ln(x) can be a real number though a part of it is infinite")]
    // -8 is a solution, as the engine has 4 for (-8)^(2/3).
    [InlineData("x^(2/3) = 4", "{ 8, -8 }", "whether -8 is a solution: for x = -8 the kernel has no value, and x ^ (2/3) is 0 or a real root")]
    [InlineData("x^(1/3) = 2", "{ 8 }", "x < 0: x ^ (1/3) is 0 or a real root")]
    [InlineData("sgn(x) = 0", "{ }", "x = 0: sgn(x) is 0 for 0")]
    // -pi and -1 are solutions for the engine.
    [InlineData("sqrt(x)^2 = -pi", "{ }", "x < 0: (sqrt(x)) ^ 2 can be a real number though a part of it is not real")]
    [InlineData("sqrt(x) * sqrt(x - 1) = -sqrt(2)", "{ }", "for x = -1 the kernel has no value")]
    // The interval has three of them.
    [InlineData("(x - 1) * (x - 1 - 10^(-12)) * (x - 1 + 10^(-12))/x = 0", "{ 1.00000000000000001 }", "whether there are other solutions: 999999999999/1000000000000 is too close to another number that can be one")]
    // 0, but the kernel does not see that. So it is not asked which side of 0 it is on.
    [InlineData("sqrt(x - 1) = 1", "{ 2, arcsin(sin(1/2)) - 1/2 }", "whether 2*arctan(")]
    // The same number twice, but the kernel does not see it.
    [InlineData("ln(x) = 1", "{ e, e + (10^(-90))^20 }", "whether exp(1) + ")]
    [InlineData("abs(x) + abs(x-1) + abs(x-2) + abs(x-3) + abs(x-4) + abs(x-5) + abs(x-6) = 30", "{ 51/7, -9/7 }", "whether there are other solutions: it is too much work to see whether")]
    public void ProvedInPart(string equation, string answer, string leftOut)
    {
        var result = Check(equation, answer);
        Assert.Equal(CheckStatus.ProvedInPart, result.Status);
        Assert.StartsWith(leftOut, result.LeftOut[0]);
    }

    [Theory]
    // No solution
    [InlineData("ln(x) = 1", "{ 3 }", "for x = 3 the left side is larger")]
    [InlineData("ln(x) = 1", "{ e, 3 }", "for x = 3 the left side is larger")]
    [InlineData("abs(x - 2) = 3", "{ 5, 1 }", "for x = 1 the right side is larger")]
    [InlineData("sqrt(x + 1) = x - 1", "{ 3, 0 }", "for x = 0 the left side is larger")]
    [InlineData("sqrt(x + 1) = x - 1", "{ 3 + 10^(-40) }", "the right side is larger")]
    [InlineData("x + ln(x) = 0", "{ 1 }", "for x = 1 the left side is larger")]
    // No value
    [InlineData("ln(x) = 1", "{ -e }", "for x = -exp(1) the left side has no real value")]
    [InlineData("ln(x) = 1", "{ 0 }", "for x = 0 the left side has no real value")]
    [InlineData("sqrt(x) = 2", "{ 4, -4 }", "for x = -4 the left side has no real value")]
    [InlineData("1/x + x = 5/2", "{ 1/2, 2, 0 }", "for x = 0 the left side has no real value")]
    [InlineData("(x^2 - 1)/(x - 1) = 0", "{ -1, 1 }", "for x = 1 the left side has no real value")]
    [InlineData("x = 1/x^2 - 1/x^2", "{ 0 }", "for x = 0 the right side has no real value")]
    [InlineData("x^0 = 1", "{ 0 }", "for x = 0 the left side has no real value")]
    [InlineData("1/x = 1/x", "{ 0 }", "for x = 0 the left side has no real value")]
    // One is missing
    [InlineData("abs(x - 2) = 3", "{ 5 }", "-1 is a solution too")]
    [InlineData("sqrt(x + 1) = x - 1", "{ }", "3 is a solution too")]
    [InlineData("1/x + x = 5/2", "{ 2 }", "1/2 is a solution too")]
    [InlineData("e^(x^2) = e", "{ 1 }", "-1 is a solution too")]
    [InlineData("x^2 = pi", "{ sqrt(pi) }", "is a solution too")]
    [InlineData("1/x^5 = 1 + 1/x", "{ }", "one between 0.8566748838545")]
    [InlineData("x^(2/3) = 4", "{ -8 }", "8 is a solution too")]
    [InlineData("1/x + 1/(x + 1) = 1", "{ (1 + sqrt(5))/2 }", "1/2 - sqrt(5/4) is a solution too")]
    [InlineData("ln(x) + ln(x + 1) = 0", "{ }", "-1/2 + sqrt(5/4) is a solution too")]
    [InlineData("ln(x) - ln(x - 1) = ln(3)", "{ }", "3/2 is a solution too")]
    [InlineData("e^(2 * x) = 1/e", "{ }", "-1/2 is a solution too")]
    // Rounded
    [InlineData("ln(x) = 1", "{ 2.71828183000000000000000000001 }", "2.71828183000 is not close to a solution")]
    [InlineData("x + ln(x) = 0", "{ 0.567143291409783872999968662210 }", "0.567143291410 is not close to a solution")]
    public void Refuted(string equation, string answer, string reason)
    {
        var result = Check(equation, answer);
        Assert.Equal(CheckStatus.Refuted, result.Status);
        Assert.Contains(reason, result.Reason);
        Assert.Contains(answer == "{ }" ? "has no real solutions" : "are exactly", result.Claim);
    }

    [Theory]
    // These are right by the engine's rules, and the kernel has no value.
    [InlineData("x^(1/3) = -2", "{ -8 }", "for x = -8 the kernel has no value, and x ^ (1/3) is 0 or a real root")]
    [InlineData("arccot(x) = pi/2", "{ 0 }", "for x = 0 the kernel has no value")]
    [InlineData("1/ln(x) = 0", "{ 0 }", "for x = 0 the kernel has no value, and 1 / ln(x) can be a real number though a part of it is infinite")]
    [InlineData("e^ln(x) = -2", "{ -2 }", "for x = -2 the kernel has no value")]
    [InlineData("sqrt(x) * sqrt(x - 1) = -sqrt(2)", "{ -1 }", "for x = -1 the kernel has no value")]
    [InlineData("-2 = x^(1/3)", "{ -8 }", "for x = -8 the kernel has no value, and x ^ (1/3) is 0 or a real root")]
    // There is a pole, and the sides change their order.
    [InlineData("1/(x - sqrt(2)) = 0", "{ 1.4142135623730950488016887242 }", "it is not shown whether a solution is close to 1.41421356237")]
    // Not all numbers that can be solutions are known, or not well enough.
    [InlineData("x^100 + 1/x = 3", "{ }", "not all roots of x^101 - 3*x + 1 are found")]
    [InlineData("e^(5 * x) - e^x = 1", "{ }", "a root of x^5 - x - 1 is not known exactly")]
    [InlineData("(x * e^x)^2 = 1", "{ }", "it is not a polynomial equation for one function of x")]
    [InlineData("(ln(2) - ln(2)) * ln(x) = 0", "{ }", "it is not a polynomial equation for one function of x")]
    [InlineData("arctan(x) = pi/2 - (10^(-90))^2", "{ }", "the kernel finds no number for ")]
    [InlineData("arctan(x) = arcsin(sin(1/2))/3", "{ }", "for x = sin(2*arctan(")]
    // Both sides are the same complex number.
    [InlineData("ln(x) = ln(x)", "{ -1 }", "for x = -1 neither side has a real value")]
    [InlineData("x + ln(x) = 0", "{ }", "it is not a polynomial equation for one function of x")]
    [InlineData("floor(x) = 1/x", "{ 1 }", "Floorf has no counterpart in the kernel")]
    [InlineData("1/x = 1", "{ i }", "i is not a real number that can be written exactly")]
    [InlineData("1/x = 1", "{ 1 provided sin(1) in RR }", "it is not shown whether the condition sin(1) in RR holds")]
    // One value of an answer is not known. So nothing is refuted, though 1 is missing.
    [InlineData("1/x^2 = 1", "{ -1, i }", "i is not a real number that can be written exactly")]
    // Which of the two is it?
    [InlineData("ln(x) = 1", "{ e, 2.71828182845904523536028747135 }", "one between 2.718281828187 and 2.718281828731 and exp(1) are too close to each other")]
    [InlineData("(x - 1) * (x - 1 - 10^(-12))/x = 0", "{ 1.00000000000000001 }", "it is not shown whether a solution is close to 1.00000000000")]
    [InlineData("a/x = 1", "{ a }", "a / x - 1 has x below a line")]
    // These are polynomial equations for one function of x, with too many roots or too high powers.
    [InlineData("(sqrt(x) + sqrt(x + 1) + sqrt(x + 2))^40 = 1", "{ }", "it is too much work to see whether it is a polynomial equation for one function of x")]
    [InlineData("sqrt(x) + sqrt(x+1) + sqrt(x+2) + sqrt(x+3) + sqrt(x+4) + sqrt(x+5) + sqrt(x+6) + sqrt(x+7) + sqrt(x+8) = 30", "{ }", "it is too much work to see whether")]
    [InlineData("e^(x/101) + e^x = 3", "{ }", "it is too much work to see whether")]
    [InlineData("e^(101 * x) + e^x = 3", "{ }", "it is too much work to see whether")]
    public void NotChecked(string equation, string answer, string reason)
    {
        var result = Check(equation, answer);
        Assert.Equal(CheckStatus.NotChecked, result.Status);
        Assert.StartsWith(reason, result.Reason);
    }

    /// <summary>Next to a multiple of 2 pi nothing is shown here, and that takes long. All numbers together have one limit, and after it nothing is refuted.</summary>
    [Theory]
    [InlineData("arccos(cos(x)) * (ln(x) - 1) = 0", "it is not a polynomial equation for one function of x")]
    // The rule for k a = c needs that ln(2) is not 0.
    [InlineData("ln(2) * (arccos(cos(x)) * (ln(x) - 1)) = 0", "the work for one check is used up")]
    [InlineData("ln(2)/(arccos(cos(x)) * (ln(x) - 1) + ln(2)) = 1", "the work for one check is used up")]
    public void TheWorkForAllNumbersHasALimit(string equation, string others)
    {
        const string Solution = "2.71828182845904523536028747135", Wrong = "9.51234567890123456789012345";
        var multiples = string.Join(", ", Enumerable.Range(1, 39).Select(k => (k * 6.283185307179586476925286767m).ToString(System.Globalization.CultureInfo.InvariantCulture)));
        foreach (var wrong in new[] { Wrong, "19/2" }) Assert.Equal(CheckStatus.Refuted, Check(equation, $"{{ {Solution}, {wrong} }}").Status);
        var result = Check(equation, $"{{ {Solution}, {multiples}, {Wrong}, 19/2 }}");
        Assert.Equal(CheckStatus.ProvedInPart, result.Status);
        Assert.StartsWith("a real solution of", result.Claim);
        Assert.Contains("one between 2.718281828", result.Claim);
        Assert.Contains(result.LeftOut, part => part.EndsWith("it is not shown whether a solution is close to 6.28318530718", StringComparison.Ordinal));
        Assert.Contains(result.LeftOut, part => part.EndsWith("it is not shown whether a solution is close to 9.51234567890, and the work for one check is used up", StringComparison.Ordinal));
        Assert.Contains("whether 19/2 is a solution: for x = 19/2 it is not shown whether the two sides are equal, and the work for one check is used up", result.LeftOut);
        Assert.Equal($"whether there are other solutions: {others}", result.LeftOut[^1]);
    }

    /// <summary>The same for numbers that the kernel can write, if it does not see whether they are solutions.</summary>
    [Fact]
    public void TheWorkForAllSignsHasALimit()
    {
        var numbers = string.Join(", ", Enumerable.Range(2, 40).Select(k => $"{k} * pi + (10^(-90))^20"));
        Assert.Equal(CheckStatus.Refuted, Check("sin(x) = 0", "{ pi, 19/2 }").Status);
        var result = Check("sin(x) = 0", $"{{ pi, {numbers}, 19/2 }}");
        Assert.Equal(CheckStatus.ProvedInPart, result.Status);
        Assert.Equal("a real solution of sin(x) = 0 is: pi", result.Claim);
        Assert.EndsWith(" are equal", result.LeftOut[0]);
        Assert.Contains("whether 19/2 is a solution: for x = 19/2 it is not shown whether the two sides are equal, and the work for one check is used up", result.LeftOut);
    }

    /// <summary>1 is a solution for the engine: (2i)^2 * 2 is -8. That the part of the line below 0 is left out for the same reason does not say so.</summary>
    [Fact]
    public void ASolutionForTheEngineIsNamedOnItsSideOfZero()
    {
        var result = Check("sqrt(x - 5) * sqrt(x - 5) * abs(sqrt(x) + 1) = -8", "{ }");
        Assert.Equal(CheckStatus.ProvedInPart, result.Status);
        Assert.Collection(result.LeftOut, part => Assert.StartsWith("x < 0: ", part), part => Assert.StartsWith("for x = 1 ", part));
    }

    /// <summary>The number that solves it is known to the engine only.</summary>
    [Fact]
    public void ByNumbers()
    {
        var result = Check("x * e^x = 1", "{ lambertw(1) }");
        Assert.Equal(CheckStatus.CheckedByNumbers, result.Status);
        Assert.Contains("only the engine says so", result.LeftOut[0]);
        // And if it is wrong, only the engine says that too.
        Assert.Equal(CheckStatus.NotChecked, Check("x * e^x = 2", "{ lambertw(1) }").Status);
        Assert.Equal(CheckStatus.NotChecked, Check("1/x = 2", "{ lambertw(1) }").Status);
    }

    /// <summary>With few digits it is said that this can be the reason.</summary>
    [Fact]
    public void FewDigits()
    {
        Entity rounded;
        using (MathS.Settings.DowncastingEnabled.Set(false)) rounded = Entity.Number.Real.Create(PeterO.Numbers.EDecimal.FromString("2.7182818"));
        var result = AnswerCheck.AreAllRealRoots("ln(x) = 1", "x", new Entity.Set.FiniteSet(rounded));
        Assert.Equal(CheckStatus.Refuted, result.Status);
        Assert.Contains("2.7182818 has only 8 digits", result.Reason);
    }

    [Theory]
    [InlineData("ln(x) = 1", "{ e }", "the real solutions of ln(x) = 1 are exactly: exp(1)")]
    [InlineData("sqrt(x + 1) = -3", "{ }", "sqrt(x + 1) = -3 has no real solutions")]
    [InlineData("x + ln(x) = 0", "{ 0.567143290409783872999968662210 }", "a real solution of x + ln(x) = 0 is: one between 0.567143290353 and 0.5671432904665")]
    [InlineData("abs(sqrt(x)) = 2", "{ 4, -4 }", "a real solution of sqrt(sqrt(x)*sqrt(x)) = 2 is: 4")]
    [InlineData("sin(x) = 0", "{ 0, pi }", "real solutions of sin(x) = 0 are: 0; pi")]
    public void TheClaimSaysWhatIsShown(string equation, string answer, string claim) => Assert.Equal(claim, Check(equation, answer).Claim);

    [Theory]
    [InlineData("ln(x) = 1", CheckStatus.Proved)]
    [InlineData("sqrt(x + 1) = x - 1", CheckStatus.Proved)]
    [InlineData("abs(x - 2) = 3", CheckStatus.Proved)]
    [InlineData("1/x + x = 5/2", CheckStatus.Proved)]
    [InlineData("e^(2 * x) - 3 * e^x + 2 = 0", CheckStatus.Proved)]
    [InlineData("sqrt(x) + sqrt(x + 1) = 5", CheckStatus.Proved)]
    [InlineData("ln(x) + ln(x + 1) = 0", CheckStatus.ProvedInPart)]
    [InlineData("ln(x)^2 - 3 * ln(x) + 2 = 0", CheckStatus.ProvedInPart)]
    public void AsTheEngineSolvesThem(string equation, CheckStatus status)
    {
        using var overTheReals = MathS.Settings.Codomain.Set(Domain.Real);
        Assert.Equal(status, AnswerCheck.AreAllRealRoots(equation, "x", equation.ToEntity().Solve("x")).Status);
    }

    /// <summary>f(g(x)) = f(g(s)), so s is a solution. Then an answer with s is not refuted, one without it is not proved, and one with another number only if that is a solution too.</summary>
    [Fact]
    public void WhatIsProvedAgreesWithTheSolutions()
    {
        string[] functions = ["ln(u)", "sqrt(u)", "1/u", "abs(u)", "e^u", "arctan(u)", "u^2", "2 - 3 * u", "u/(u + 5)", "u^2 + u", "2^u - 2^(2 * u)", "u + sqrt(u + 9)"];
        var (random, counts) = (new Random(1), new Dictionary<(CheckStatus, string), int>());
        for (var k = 0; k < 80; k++)
        {
            var s = random.Next(-4, 9);
            Entity At(Entity x, int f, int g) => functions[f].ToEntity().Substitute("u", functions[g].ToEntity().Substitute("u", x));
            var (f, g, other) = (random.Next(functions.Length), random.Next(functions.Length), s + random.Next(1, 4));
            double Value(int x) => At(x, f, g).Evaled is Entity.Number.Complex { ImaginaryPart.IsZero: true } value ? (double)value.RealPart : double.NaN;
            if (!double.IsFinite(Value(s)) || Math.Abs(Value(s)) is > 1e6 or < 1e-6) continue;
            var equation = new Entity.Equalsf(At("x", f, g), At(s, f, g));
            foreach (var (kind, answer, isRight) in new (string, Entity[], bool?)[] { ("s", [s], null), ("none", [], false), ("s and another", [s, other], Math.Abs(Value(s) - Value(other)) < 1e-9 ? null : false) })
            {
                var result = AnswerCheck.AreAllRealRoots(equation, "x", new Entity.Set.FiniteSet(answer));
                counts[(result.Status, kind)] = counts.GetValueOrDefault((result.Status, kind)) + 1;
                // Without the whole list of solutions a claim can only be in part. That says what is left out.
                if (isRight == false) Assert.True(result.Status != CheckStatus.Proved, $"{equation}: {result}");
                // It may be that another one is missing.
                if (isRight is null && result.Status == CheckStatus.Refuted) Assert.True(result.Reason.EndsWith("is a solution too", StringComparison.Ordinal) || result.Reason.EndsWith("given", StringComparison.Ordinal), $"{equation}: {result}");
            }
        }
        output.WriteLine(string.Join("; ", counts.OrderBy(one => one.Key).Select(one => $"{one.Key}: {one.Value}")));
        Assert.True(counts.Where(one => one.Key.Item1 == CheckStatus.Proved).Sum(one => one.Value) > 15);
        Assert.True(counts.Where(one => one.Key.Item1 == CheckStatus.Refuted).Sum(one => one.Value) > 50);
    }
}
