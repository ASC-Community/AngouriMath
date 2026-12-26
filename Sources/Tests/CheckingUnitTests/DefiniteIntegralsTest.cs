//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using AngouriMath.Extensions;
using AngouriMath.Kernel;
using Xunit;
using Xunit.Abstractions;

namespace AngouriMath.Checking.Tests;

/// <summary>Claims about integrals from a to b, from the entity to the status.</summary>
public class DefiniteIntegralsTest(ITestOutputHelper output)
{
    private const string Improper = ". It is meant as an improper integral: a limit at infinity, and at each x where there is no value";

    private static Checked Check(string f, string from, string to, string value, string? F = null) => AnswerCheck.IsDefiniteIntegral(f, "x", from, to, value, F?.ToEntity());

    /// <summary>What the engine answers over the real numbers.</summary>
    [Theory]
    [InlineData("ln(x)", "1", "e", "the integral of ln(x) from 1 to exp(1) is exp(1)*ln(exp(1)) - exp(1) - (1*ln(1) - 1)")]
    [InlineData("1/sqrt(x)", "0", "1", "the integral of 1/sqrt(x) from 0 to 1 is 2*sqrt(1) - 2*sqrt(0)" + Improper)]
    [InlineData("sqrt(1 - x^2)", "0", "1", null)]
    [InlineData("1/(1 + x^2)", "-oo", "+oo", "the integral of 1/(1 + x*x) from -infinity to infinity is 2*(pi/2)/2 - 2*((-pi)/2)/2" + Improper)]
    [InlineData("e^(-x)", "0", "+oo", "the integral of exp(-x) from 0 to infinity is 0 - (-exp(0))" + Improper)]
    // The other way round, and with a jump of the antiderivative at pi.
    [InlineData("e^(-x)", "+oo", "0", "the integral of exp(-x) from infinity to 0 is -exp(0)" + Improper)]
    [InlineData("x", "3", "1", "the integral of x from 3 to 1 is -4")]
    [InlineData("1/(2 + cos(x))", "0", "2 * pi", null)]
    [InlineData("1/x", "2", "2", "the integral of 1/x from 2 to 2 is ln(sqrt(4)) - ln(sqrt(4))")]
    // For a few x there is no value, and that changes no integral.
    [InlineData("(x^2 - 1)/(x - 1)", "0", "2", "the integral of (x*x - 1)/(x - 1) from 0 to 2 is 4" + Improper)]
    [InlineData("sgn(x)", "-1", "2", null)]
    // The engine has no antiderivative of these, but one if the sign of what is in |...| is a letter.
    [InlineData("abs(x^2 - 1)", "-2", "2", "the integral of sqrt((x*x - 1)*(x*x - 1)) from -2 to 2 is 4")]
    [InlineData("e^(-abs(x))", "-oo", "+oo", "the integral of exp(-sqrt(x*x)) from -infinity to infinity is 2" + Improper)]
    [InlineData("abs(x) * abs(x - 1)/(1 + abs(x))", "-2", "2", null)]
    [InlineData("1/x", "-1", "1", "1/x has no integral from -1 to 1, also no improper one (an infinite one counts as none), as it grows without limit next to x = 0: on one side the integrand is at least k/(h*ln(1/h)) in size, for h = |x| and some k > 0")]
    [InlineData("tan(x)", "0", "pi", "sin(x)/cos(x) has no integral from 0 to pi, also no improper one (an infinite one counts as none), as it grows without limit next to x = pi/2: on one side the integrand is at least k/(h*ln(1/h)) in size, for h = |x - pi/2| and some k > 0")]
    [InlineData("1/(x^2 - 2)", "0", "+oo", "1/(x*x - 2) has no integral from 0 to infinity, also no improper one (an infinite one counts as none), as it grows without limit next to x = sqrt(2): on one side the integrand is at least k/(h*ln(1/h)) in size, for h = |x - sqrt(2)| and some k > 0")]
    public void TheEngineIsRight(string f, string from, string to, string? claim)
    {
        using var overTheReals = MathS.Settings.Codomain.Set(Domain.Real);
        var result = AnswerCheck.IsDefiniteIntegral(f, "x", from, to, f.ToEntity().Integrate("x", from, to));
        output.WriteLine($"{result}");
        Assert.Equal((CheckStatus.Proved, ""), (result.Status, result.Reason));
        Assert.Empty(result.LeftOut);
        if (claim is not null) Assert.Equal(claim, result.Claim);
    }

    [Theory]
    // Only the principal value is 0. And F(1) - F(-1) = -2 for F = -1/x.
    [InlineData("1/x", "-1", "1", "0", "there is no integral, also no improper one, as it grows without limit next to x = 0: on one side the integrand is at least k/(h*ln(1/h)) in size, for h = |x| and some k > 0")]
    [InlineData("1/x^2", "-1", "1", "-2", "there is no integral, also no improper one, as it grows without limit next to x = 0: on one side the integrand is at least k/(h*ln(1/h)) in size, for h = |x| and some k > 0")]
    // The value has more than 10 digits and stands for an interval.
    [InlineData("1/x^2", "-1", "1", "0.69314718056", "it grows without limit next to x = 0: ")]
    [InlineData("1/(x * ln(x))", "1/2", "2", "0", "it grows without limit next to x = 1: ")]
    [InlineData("log(x, 2)", "1/2", "2", "0", "it grows without limit next to x = 1: ")]
    [InlineData("x^(-1)", "0", "1", "3", "it grows without limit next to x = 0: ")]
    [InlineData("(x^2 - 2)^(-1)", "1", "2", "0", "it grows without limit next to x = sqrt(2): ")]
    [InlineData("sec(x)", "3 * pi", "4 * pi", "3", "it grows without limit next to x = 7/2*pi: ")]
    [InlineData("cot(x)", "-4", "-2", "3", "it grows without limit next to x = -pi: ")]
    [InlineData("csc(x)", "2", "4", "3", "it grows without limit next to x = pi: ")]
    [InlineData("1/(x - 1)", "0", "1", "2.5", "it grows without limit next to x = 1: ")]
    [InlineData("x^2", "0", "1", "1/3 + 10^(-40)", "the integral is F(b) - F(a), and that is smaller")]
    [InlineData("x^2", "1", "0", "1/3", "the integral is F(b) - F(a), and that is smaller")]
    [InlineData("e^(-x)", "0", "+oo", "1 - 10^(-40)", "the integral is F(b) - F(a), with a limit where F has no value, and that is larger")]
    // The engine has no antiderivative with a term, and the bounds of f are enough.
    [InlineData("e^(-x^2)", "0", "1", "1", "the integral is smaller, by the bounds of f")]
    [InlineData("e^(-x^2)", "0", "1", "1/2", "the integral is larger, by the bounds of f")]
    [InlineData("e^(-x^2)", "0", "1", "0.5", "the integral is larger, by the bounds of f")]
    // Not infinite, and not without a value.
    [InlineData("1/sqrt(x)", "0", "1", "+oo", "there is one: the integral is F(b) - F(a), and that is larger than 0")]
    [InlineData("x", "-1", "0", "NaN", "there is one: the integral is F(b) - F(a), and that is smaller than 0")]
    [InlineData("x", "-1", "1", "-oo", "there is one: it is 0")]
    public void Refuted(string f, string from, string to, string value, string reason)
    {
        var result = Check(f, from, to, value);
        output.WriteLine($"{result}");
        Assert.Equal(CheckStatus.Refuted, result.Status);
        Assert.Contains(reason, result.Reason);
        Assert.Empty(result.LeftOut);
    }

    [Theory]
    // f changes no sign, and the kernel sees it.
    [InlineData("1/sqrt(x)", "1", "+oo", "+oo", "infinity", true)]
    [InlineData("-1/sqrt(x)", "1", "+oo", "-oo", "-infinity", true)]
    [InlineData("1/sqrt(x)", "+oo", "1", "-oo", "-infinity", true)]
    [InlineData("abs(1/x)", "-1", "1", "+oo", "infinity", true)]
    [InlineData("1/x^2", "-1", "1", "+oo", "infinity", false)]
    [InlineData("1/x^2", "1", "-1", "-oo", "-infinity", false)]
    [InlineData("-1/x", "0", "1", "-oo", "-infinity", false)]
    [InlineData("1/x", "-1", "0", "-oo", "-infinity", false)]
    [InlineData("1/x", "0", "-1", "+oo", "infinity", false)]
    [InlineData("1/(x - 3)", "pi", "3", "-oo", "-infinity", false)]
    [InlineData("1/x^2", "0", "1", "+oo - 1", "infinity", false)]
    // There is no pole.
    [InlineData("1/x", "1", "+oo", "+oo", "infinity", false)]
    [InlineData("1/x", "-oo", "-1", "-oo", "-infinity", false)]
    [InlineData("1/(x * ln(x))", "2", "+oo", "+oo", "infinity", false)]
    [InlineData("e^x", "-oo", "+oo", "+oo", "infinity", false)]
    [InlineData("x^2", "-oo", "+oo", "+oo", "infinity", false)]
    // For x below 0 the kernel has no value, and the engine has one that goes to -infinity. So the answer is wrong, and what is left out says why.
    [InlineData("x^(1/3)", "-oo", "+oo", "+oo", "infinity", false)]
    // The engine does not find this zero. It is an end, or the kernel says that it finds no value next to it.
    [InlineData("1/(cos(x - 99) - ln(x - 98) - 1)", "99", "+oo", "-oo", "-infinity", false)]
    public void AnInfiniteIntegral(string f, string from, string to, string value, string what, bool isAllOfIt)
    {
        var result = Check(f, from, to, value);
        output.WriteLine($"{result}");
        Assert.Equal(isAllOfIt ? CheckStatus.Proved : CheckStatus.ProvedInPart, result.Status);
        Assert.Contains($" is {what}, as it grows without limit ", result.Claim);
        Assert.Equal(isAllOfIt ? [] : ["whether the rest of it has a real value or goes to this infinity too: if not, this answer is wrong"], result.LeftOut);
    }

    [Theory]
    [InlineData("1/x^2", "-1", "1", "-oo", "infinity", "next to x = 0: ")]
    [InlineData("1/x", "-1", "0", "+oo", "-infinity", "next to x = 0: ")]
    [InlineData("1/x^2", "1", "-1", "+oo", "-infinity", "next to x = 0: ")]
    [InlineData("1/x", "1", "+oo", "-oo", "infinity", "for x that goes to infinity: ")]
    [InlineData("1/x", "0", "-oo", "-oo", "infinity", "next to x = 0: ")]
    [InlineData("1/(cos(x - 99) - ln(x - 98) - 1)", "99", "+oo", "+oo", "-infinity", "next to x = 99: ")]
    // One part goes to infinity and one to -infinity, so both are wrong.
    [InlineData("x", "-oo", "+oo", "+oo", "-infinity", "for x that goes to -infinity: ")]
    [InlineData("x", "-oo", "+oo", "-oo", "infinity", "for x that goes to infinity: ")]
    [InlineData("1/x", "-1", "1", "+oo", "-infinity", "next to x = 0: ")]
    [InlineData("1/(x - 1)^2 - 1/x", "0", "2", "+oo", "-infinity", "next to x = 0: ")]
    public void AWrongInfinityIsRefuted(string f, string from, string to, string value, string goesTo, string where)
    {
        var result = Check(f, from, to, value);
        output.WriteLine($"{result}");
        Assert.Equal(CheckStatus.Refuted, result.Status);
        Assert.StartsWith($"a part of it goes to {goesTo}, as it grows without limit {where}", result.Reason);
    }

    [Theory]
    [InlineData("1/x^2", "0", "1", "1/0^2")]
    [InlineData("1/(cos(x - 99) - ln(x - 98) - 1)", "98 + 1/2", "99 + 1/2", "NaN")]
    [InlineData("x", "-oo", "+oo", "NaN")]
    [InlineData("x/(x^2 + 1)", "-oo", "+oo", "NaN")]
    public void NoIntegralIsProved(string f, string from, string to, string value)
    {
        var result = Check(f, from, to, value);
        output.WriteLine($"{result}");
        Assert.Equal(CheckStatus.Proved, result.Status);
        Assert.Contains(" has no integral from ", result.Claim);
        Assert.Contains(", as it grows without limit ", result.Claim);
        Assert.Equal(value != "NaN", result.Claim.Contains(", as the answer has no value"));
    }

    /// <summary>There is no integral. That refutes an answer that is a number, and not one without a value: the engine has none for most of these, and then it is right. Two of them are not real numbers.</summary>
    [Theory]
    [InlineData("0^0")]
    [InlineData("0^0 + 1")]
    [InlineData("abs(0^0)")]
    [InlineData("tan(pi/2)")]
    [InlineData("log(1, 2)")]
    [InlineData("1/((-8)^(1/3) + 2)")]
    [InlineData("1/(cos(pi/7) - cos(2pi/7) + cos(3pi/7) - 1/2)")]
    [InlineData("arcsin(2)")]
    [InlineData("ln(-1)")]
    public void AnAnswerWithoutAShownValueIsNotRefuted(string value)
    {
        foreach (var (f, from) in new[] { ("1/x", "0"), ("1/x", "-1"), ("1/x^2", "-1") })
        {
            var result = Check(f, from, "1", value);
            output.WriteLine($"{result}");
            Assert.Equal((CheckStatus.NotChecked, "no value is shown for the answer"), (result.Status, result.Reason));
            Assert.Equal(CheckStatus.Refuted, Check(f, from, "1", "5").Status);
        }
    }

    /// <summary>The integral is infinite, so no number is the integral. Both answers are right.</summary>
    [Theory]
    [InlineData("0^(-pi)", CheckStatus.Proved, "1/x has no integral from 0 to 1, also no improper one (an infinite one counts as none), as the answer has no value, as it grows without limit next to x = 0: ")]
    [InlineData("-ln(0^pi)", CheckStatus.ProvedInPart, "the integral of 1/x from 0 to 1 is infinity, as it grows without limit next to x = 0: ")]
    public void NaNAndInfinityCanBothBeRight(string value, CheckStatus status, string claim)
    {
        var result = Check("1/x", "0", "1", value);
        output.WriteLine($"{result}");
        Assert.Equal(status, result.Status);
        Assert.StartsWith(claim, result.Claim);
    }

    /// <summary>Some of these answers are right.</summary>
    [Theory]
    [InlineData("e^(-x^2)", "0", "1", "integral(e^(-x^2), x, 0, 1)", "the answer is still an integral")]
    [InlineData("e^(-x^2)", "0", "1", "1 - integral(e^(-x^2), x, 0, 1)", "the answer is still an integral")]
    [InlineData("a * x", "0", "1", "a/2", "next to the variable of the integral there is a, and the kernel knows integrals without other letters only")]
    [InlineData("x", "a", "b", "b^2/2 - a^2/2", "next to the variable of the integral there are a, b, and the kernel knows integrals without other letters only")]
    [InlineData("a * x", "0", "1", "1/2", "next to the variable of the integral there is a, and the kernel knows integrals without other letters only")]
    [InlineData("x", "a", "1", "1/2", "next to the variable of the integral there is a, and the kernel knows integrals without other letters only")]
    [InlineData("x", "0", "1", "a", "next to the variable of the integral there is a, and the kernel knows integrals without other letters only")]
    // This x is not the one of f.
    [InlineData("x", "0", "x", "x^2/2", "next to the variable of the integral there is x, and the kernel knows integrals without other letters only")]
    [InlineData("e^(-x^2)", "0", "1", "sqrt(pi)/2 * erf(1)", "Erff has no counterpart in the kernel")]
    [InlineData("sqrt(x)", "-1", "0", "2/3 * i", "i is not a real number that can be written exactly")]
    // No real values, or only the engine has them. For the second one this is right.
    [InlineData("sqrt(x)", "-1", "0", "2/3", "it is not shown that F has a value")]
    [InlineData("x^(1/3)", "-1", "1", "0", "it is not shown that F has a value")]
    // For x below 0 the integrand is not real, and the kernel can only say that it is not this one.
    [InlineData("(2 + sqrt(x))/x", "-1", "0", "5", "it is not shown that F has a value")]
    [InlineData("(2 + sqrt(x))/x", "-1", "0", "NaN", "it is not shown that the integrand grows without limit anywhere")]
    [InlineData("sin(x)", "0", "+oo", "NaN", "it is not shown that the integrand grows without limit anywhere")]
    [InlineData("1/x", "0", "0", "NaN", "it is not shown that the integrand grows without limit anywhere")]
    [InlineData("domain(x^2, ZZ)", "0", "1", "1/3", "a part of the kind Powf has the codomain Integer, which may change its value")]
    [InlineData("x", "0", "domain(1/2, ZZ)", "1/8", "which may change its value")]
    [InlineData("x", "0", "1/2", "domain(1/8, ZZ)", "which may change its value")]
    [InlineData("x", "0", "1", "domain(1/2 provided 1 = 1, ZZ)", "which may change its value")]
    [InlineData("x mod 1", "0", "1", "1/2", "Modf has no counterpart in the kernel")]
    [InlineData("x", "ln(0) / ln(0)", "1", "1/2", "it is not shown that both ends have a value")]
    [InlineData("x", "+oo", "+oo", "0", "both ends are the same infinity")]
    [InlineData("x", "NaN", "1", "0", "NaN is not a real number that can be written exactly")]
    // What the engine makes of it has infinity in it.
    [InlineData("1/x", "0", "1", "(1 + e^(-10^6))^(+oo)", "there is no rule for an infinity in the answer")]
    public void NotChecked(string f, string from, string to, string value, string reason)
    {
        var result = Check(f, from, to, value);
        output.WriteLine($"{result}");
        Assert.Equal(CheckStatus.NotChecked, result.Status);
        Assert.Contains(reason, result.Reason);
    }

    /// <summary>A rounded number stands for an interval, and is never said to be the integral.</summary>
    [Theory]
    [InlineData("1/x", "1", "2", "0.69314718056", CheckStatus.Proved, "is between 0.6931471804906 and 0.6931471806294")]
    [InlineData("1/x", "2", "1", "-0.69314718056", CheckStatus.Proved, "is between -0.6931471806294 and -0.6931471804906")]
    [InlineData("1/x", "1", "2", "0.6931471804", CheckStatus.Refuted, "is between 0.6931471803306 and 0.6931471804694")]
    [InlineData("1/x", "1", "2", "0.6931471807", CheckStatus.Refuted, "is between 0.6931471806306 and 0.6931471807694")]
    // The engine reads a short one as a fraction.
    [InlineData("1/x", "1", "2", "0.69315", CheckStatus.Refuted, "is 13863/20000")]
    [InlineData("e^(-x^2)", "0", "1", "0.746824132812427", CheckStatus.NotChecked, "is between")]
    public void ARoundedNumberIsAnInterval(string f, string from, string to, string value, CheckStatus status, string claim)
    {
        var result = Check(f, from, to, value);
        output.WriteLine($"{result}");
        Assert.Equal(status, result.Status);
        Assert.Contains(claim, result.Claim);
    }

    /// <summary>These are equal, and the algebra of the kernel does not know it: cos(pi/7) - cos(2 pi/7) + cos(3 pi/7) = 1/2.</summary>
    [Theory]
    [InlineData("0", CheckStatus.CheckedByNumbers)]
    [InlineData("10^(-29)", CheckStatus.Refuted)]
    [InlineData("10^(-40)", CheckStatus.Refuted)]
    public void EqualInAllDigits(string error, CheckStatus status)
    {
        var result = Check("1", "0", "cos(pi/7) - cos(2pi/7) + cos(3pi/7)", $"1/2 + {error}");
        output.WriteLine($"{result}");
        Assert.Equal(status, result.Status);
    }

    /// <summary>It has 2^60 parts, and is written with 61 objects.</summary>
    [Fact]
    public void AnAnswerWithEqualPartsEnds()
    {
        Entity value = "sin(1)";
        for (var k = 0; k < 60; k++) value = value + value;
        foreach (var result in new[] { AnswerCheck.IsDefiniteIntegral("x", "x", 0, 1, value), AnswerCheck.IsDefiniteIntegral("x", "x", 0, value, 1), AnswerCheck.IsDefiniteIntegral("x", "x", 0, 1, 1, value * "x") })
        {
            output.WriteLine($"{result}");
            Assert.NotEqual(CheckStatus.Proved, result.Status);
        }
    }

    /// <summary>F is only a help. With a wrong one nothing wrong is said. If it does not help, the engine is asked for its own.</summary>
    [Theory]
    [InlineData("x^2", "0", "1", "1/3", "x^3/3", CheckStatus.Proved)]
    [InlineData("x^2", "0", "1", "1/3", "x^3/3 + C", CheckStatus.Proved)]
    // One |...| in the other, and none is given: the engine is asked with a letter for each sign.
    [InlineData("abs(abs(x) + 2)", "-1", "1", "5", null, CheckStatus.Proved)]
    [InlineData("abs(abs(x) + 2)", "-1", "1", "5 + 10^(-40)", null, CheckStatus.Refuted)]
    [InlineData("x^2", "0", "1", "1/3", "x^3/3 provided x > 5", CheckStatus.Proved)]
    [InlineData("x^2", "0", "1", "1/3", "piecewise(x provided x > 5, x^3/3 provided x < 5)", CheckStatus.Proved)]
    [InlineData("x^2", "0", "1", "1/2", "x^2/2", CheckStatus.Refuted)]
    [InlineData("e^(-x^2)", "0", "1", "0.746824132812427", "x", CheckStatus.NotChecked)]
    [InlineData("x^2", "0", "1", "1/3", "a", CheckStatus.Proved)]
    [InlineData("e^(-x^2)", "0", "1", "0.746824132812427", "a", CheckStatus.NotChecked)]
    // F' and f are the same at many points. That is no comparison of the integral with its value.
    [InlineData("cos(x)", "0", "1", "sin(1)", "2sin(x) * (cos(pi/7) - cos(2pi/7) + cos(3pi/7))", CheckStatus.Proved)]
    [InlineData("x^2", "0", "1", "1/3", "domain(x^3/3, RR)", CheckStatus.Proved)]
    public void TheHelpNeedNotBeRight(string f, string from, string to, string value, string? F, CheckStatus status)
    {
        var result = Check(f, from, to, value, F);
        output.WriteLine($"{result}");
        Assert.Equal(status, result.Status);
    }

    /// <summary>A false condition is never proved, and one that is not decided is named. e + pi is irrational, as far as anyone knows. erf(20) is less than 1, and the engine rounds it to 1.</summary>
    [Theory]
    [InlineData("x", "1/2 provided 1 = 1", CheckStatus.Proved, "", "")]
    [InlineData("x", "(1 provided not 2 = 1) - 1/2", CheckStatus.Proved, "", "")]
    [InlineData("x", "1/2 provided pi > 3 and (e = 2 or not 1 <= 0)", CheckStatus.Proved, "", "")]
    [InlineData("x", "1/2 provided 1 >= 1 and 1 <= 1", CheckStatus.Proved, "", "")]
    [InlineData("x", "1/2 provided 1 > 1 or 1 < 1", CheckStatus.Refuted, "", "there is one: the integral is F(b) - F(a), and that is larger than 0")]
    [InlineData("x", "1/2 provided 1 = 2 and erf(20) = 1", CheckStatus.ProvedInPart, "whether the condition 1 = 2 and erf(20) = 1 is right", "")]
    [InlineData("x", "1/2 provided 1 = 2", CheckStatus.Refuted, "", "there is one: the integral is F(b) - F(a), and that is larger than 0")]
    [InlineData("x", "1/2 provided pi > 3 and e >= 3", CheckStatus.Refuted, "", "there is one: the integral is F(b) - F(a), and that is larger than 0")]
    [InlineData("1/x", "5 provided 1 = 2", CheckStatus.NotChecked, "", "the condition 1 = 2 of the answer does not hold, so it has no value")]
    [InlineData("1/x", "+oo provided 1 = 2", CheckStatus.NotChecked, "", "the condition 1 = 2 of the answer does not hold, so it has no value")]
    [InlineData("x", "1/2 provided erf(20) in {1}", CheckStatus.ProvedInPart, "whether the condition erf(20) in { 1 } is right", "")]
    [InlineData("x", "1/3 provided erf(20) = 1", CheckStatus.NotChecked, "", "without the condition erf(20) = 1 it is false: the integral is F(b) - F(a), and that is larger")]
    [InlineData("x", "1/2 provided 1 = 1 or erf(20) = 1", CheckStatus.ProvedInPart, "whether the condition 1 = 1 or erf(20) = 1 is right", "")]
    [InlineData("x", "1/2 provided 1 / 0 = 1 / 0", CheckStatus.ProvedInPart, "whether the condition 1 / 0 = 1 / 0 is right", "")]
    [InlineData("x", "(1 provided erf(20) = 1) - (1/2 provided pi in QQ)", CheckStatus.ProvedInPart, "whether the condition erf(20) = 1 is right; whether the condition pi in QQ is right", "")]
    // With a division by 0 in it, the engine was asked before, and the condition was lost.
    [InlineData("x^2", "1/3 + 1/ln(0) provided not (e + pi in QQ)", CheckStatus.ProvedInPart, "whether the condition not e + pi in QQ is right", "")]
    [InlineData("x^2", "1/3 + 1/ln(0) provided erf(20) in {1}", CheckStatus.ProvedInPart, "whether the condition erf(20) in { 1 } is right", "")]
    [InlineData("x^2", "1/3 + 1/ln(0) provided not (erf(20) in {1})", CheckStatus.ProvedInPart, "whether the condition not erf(20) in { 1 } is right", "")]
    [InlineData("1/x", "-ln(0) provided erf(20) in {1}", CheckStatus.ProvedInPart, "whether the rest of it has a real value or goes to this infinity too: if not, this answer is wrong; whether the condition erf(20) in { 1 } is right", "")]
    [InlineData("1/x", "ln(0) provided erf(20) in {1}", CheckStatus.NotChecked, "", "without the condition erf(20) in { 1 } it is false: a part of it goes to infinity, as it grows")]
    public void AConditionIsProvedOrNamed(string f, string value, CheckStatus status, string leftOut, string reason)
    {
        var result = Check(f, "0", "1", value);
        output.WriteLine($"{result}");
        Assert.Equal((status, leftOut), (result.Status, string.Join("; ", result.LeftOut)));
        Assert.StartsWith(reason, result.Reason);
        Assert.Equal(reason == "", result.Reason == "");
        Assert.Equal(status == CheckStatus.Refuted, result.Claim.EndsWith(", as the answer has no value"));
    }

    /// <summary>What only the engine says is named for each status, and it is no refutation.</summary>
    [Theory]
    [InlineData("0", "0 * (+oo) + 1", CheckStatus.NotChecked, "0 has no integral from 0 to 1, also no improper one (an infinite one counts as none)", "", "But only the engine says that 0 * +oo + 1 is NaN")]
    [InlineData("1/x", "cos(+oo)", CheckStatus.ProvedInPart, "1/x has no integral from 0 to 1, also no improper one (an infinite one counts as none), as it grows", "whether cos(+oo) is NaN: only the engine says so", "")]
    [InlineData("5", "erf(+oo) / 2", CheckStatus.NotChecked, "the integral of 5 from 0 to 1 is 1/2", "", "But only the engine says that erf(+oo) / 2 is 1/2")]
    [InlineData("1/2", "erf(+oo) / 2", CheckStatus.ProvedInPart, "the integral of 1/2 from 0 to 1 is 1/2", "whether erf(+oo) / 2 is 1/2: only the engine says so", "")]
    [InlineData("1/x", "(+oo)^(+oo)", CheckStatus.ProvedInPart, "the integral of 1/x from 0 to 1 is infinity, as it grows", "whether the rest of it has a real value or goes to this infinity too: if not, this answer is wrong; whether +oo ^ +oo is +oo: only the engine says so", "")]
    public void WhatTheEngineSaysIsNamed(string f, string value, CheckStatus status, string claim, string leftOut, string reason)
    {
        var result = Check(f, "0", "1", value);
        output.WriteLine($"{result} {string.Join("; ", result.LeftOut)}");
        Assert.Equal(status, result.Status);
        Assert.StartsWith(claim, result.Claim);
        Assert.Equal(leftOut, string.Join("; ", result.LeftOut));
        Assert.EndsWith(reason, result.Reason);
    }

    /// <summary>erf(20) and 1 - 10^(-101) are below 1, and 1 + 10^(-101) is above it. The engine rounds all of them to 1. So what it works out is no part of a claim.</summary>
    [Theory]
    [InlineData("limit(erf(20)^t, t, +oo)")]
    [InlineData("limit((1 + 10^(-101))^t, t, +oo)")]
    [InlineData("limit(e^(-10^20) * t, t, +oo)")]
    [InlineData("(10^(-101))!")]
    [InlineData("piecewise(5 provided erf(20) in {1}, 7)")]
    [InlineData("sum(erf(20), k, 1, 1)")]
    [InlineData("erf(20)^(+oo)")]
    [InlineData("derivative(erf(20) * t, t)")]
    public void WhatOnlyTheEngineKnowsIsNotProved(string value)
    {
        foreach (var f in new[] { "0", "1", "5", "7", "1/x", "-1/x" })
            foreach (var answer in new[] { value, $"{value} + 1/ln(0)", $"{value} - ln(0)" })
            {
                var result = Check(f, "0", "1", answer);
                output.WriteLine($"{f}, {answer}: {result}");
                Assert.True(result.Status == CheckStatus.NotChecked || result.Status == CheckStatus.ProvedInPart && result.LeftOut.Any(text => text.EndsWith(": only the engine says so")), $"{f}, {answer}: {result}");
            }
    }

    /// <summary>What the rules of <see cref="AnswerValue"/> give. NaN is no value, and "?" is what they cannot work out.</summary>
    [Theory]
    [InlineData("+oo + 1", "+oo")]
    [InlineData("1 - (+oo)", "-oo")]
    [InlineData("+oo - (+oo)", "NaN")]
    [InlineData("+oo + (+oo)", "+oo")]
    [InlineData("+oo - (-oo)", "+oo")]
    [InlineData("(e - 3) * (+oo)", "-oo")]
    [InlineData("(sqrt(2)^2 - 2) * (+oo)", "?")]
    [InlineData("0 * (+oo)", "?")]
    [InlineData("(-oo) * (-oo)", "+oo")]
    [InlineData("5 / (-oo)", "0")]
    [InlineData("(+oo) / (2 - e)", "-oo")]
    [InlineData("(+oo) / (+oo)", "NaN")]
    [InlineData("(+oo) / 0", "NaN")]
    [InlineData("1 / (1 - 1)", "NaN")]
    [InlineData("1 / (pi - 22/7)^(+oo)", "?")]
    [InlineData("0^(-1)", "NaN")]
    [InlineData("0^(-2/3)", "NaN")]
    [InlineData("0^(-pi)", "NaN")]
    [InlineData("0^pi + 1", "1")]
    [InlineData("0^(sqrt(2)^2 - 2)", "?")]
    [InlineData("0^(-2)", "NaN")]
    [InlineData("0^erf(20)", "?")]
    // It is not known whether the base is 0.
    [InlineData("Ei(1)^(-1)", "?")]
    [InlineData("0^(ln(-1))", "?")]
    [InlineData("(+oo)^(1 - pi)", "0")]
    [InlineData("(+oo)^(pi - 3)", "+oo")]
    [InlineData("(+oo)^(sin(pi))", "?")]
    [InlineData("(-oo)^(6/3)", "+oo")]
    [InlineData("(-oo)^(-7/2)", "?")]
    [InlineData("(-oo)^pi", "?")]
    [InlineData("(-oo)^(-pi)", "?")]
    [InlineData("(-oo)^3", "-oo")]
    [InlineData("(-oo)^4", "+oo")]
    [InlineData("(-oo)^(-3)", "0")]
    [InlineData("(+oo)^(1/2)", "+oo")]
    [InlineData("(+oo)^(-3/2)", "0")]
    [InlineData("(-oo)^(1/2)", "?")]
    [InlineData("(-oo)^(1/3)", "?")]
    [InlineData("(+oo)^0", "?")]
    [InlineData("2^(+oo)", "+oo")]
    [InlineData("(1/2)^(+oo)", "0")]
    [InlineData("(1/2)^(-oo)", "+oo")]
    [InlineData("1^(+oo)", "?")]
    [InlineData("(-2)^(+oo)", "?")]
    [InlineData("0^(+oo)", "?")]
    [InlineData("ln(0)", "-oo")]
    [InlineData("ln(+oo)", "+oo")]
    [InlineData("ln(-oo)", "?")]
    [InlineData("log(1/2, 0)", "+oo")]
    [InlineData("log(1, 0)", "NaN")]
    [InlineData("log(2, +oo)", "+oo")]
    [InlineData("arctan(-oo) * 2/pi", "-1")]
    [InlineData("abs(-oo)", "+oo")]
    [InlineData("abs(1 - 1)", "0")]
    [InlineData("sgn(-oo)", "-1")]
    [InlineData("Ei(0)", "-oo")]
    [InlineData("Ci(0)", "-oo")]
    [InlineData("li(1)", "-oo")]
    [InlineData("Ei(1) + (+oo)", "?")]
    [InlineData("sin(1/0)", "NaN")]
    [InlineData("cos(+oo)", "?")]
    [InlineData("1 / 0 * 0", "NaN")]
    [InlineData("-(-oo) * 10^(-1000)", "+oo")]
    [InlineData("0 * limit(t, t, +oo)", "?")]
    [InlineData("+oo + Ei(1)", "?")]
    [InlineData("+oo - Ei(1)", "?")]
    [InlineData("Ei(1) * 0", "?")]
    [InlineData("Ei(1) / (+oo)", "?")]
    [InlineData("ln(-2)", "?")]
    [InlineData("(+oo)^(+oo)", "?")]
    [InlineData("(1/ln(0))^2", "0")]
    [InlineData("0^(4/3) + 1", "1")]
    [InlineData("(1/ln(0) + 2)^3", "8")]
    [InlineData("abs(sin(pi)) + sgn(sin(pi))", "0")]
    [InlineData("(1 - 1)^(1/3)", "0")]
    [InlineData("abs(1/ln(0) - 2)", "2")]
    [InlineData("abs(1/ln(0)) + sgn(1/ln(0))", "0")]
    [InlineData("(1 provided 1 = 2) + 1", "NaN")]
    [InlineData("(1 provided 2 = 2) + 1", "2")]
    public void TheRulesForInfinity(string answer, string value)
    {
        var worked = new AnswerValue("x").Of(answer);
        output.WriteLine($"{worked}");
        if (worked is Entity.Number.Real { IsFinite: false }) Assert.Equal(value, $"{worked}");
        else if (new Translation("x", worked).Of(worked) is { } term && Enclosure.Of(term, 256) is { } known) Assert.True(known.Low <= int.Parse(value) && known.High >= int.Parse(value), $"{term}");
        else Assert.Equal("?", value);
    }

    /// <summary>Which F it is about is said, and that is not the one of the engine if one was given.</summary>
    [Theory]
    [InlineData("e^(-x^2)", null, "the engine finds no antiderivative that the kernel can read, and without an antiderivative this can only be refuted")]
    [InlineData("e^(-x^2)", "erf(x)", "neither the antiderivative that was given nor one of the engine is one that the kernel can read, and without an antiderivative this can only be refuted")]
    [InlineData("e^(-x^2)", "x", "F' = f is false for the antiderivative F that was given: ")]
    public void ItIsSaidWhichFIsMeant(string f, string? F, string reason) => Assert.StartsWith(reason, Check(f, "0", "1", "0.746824132812427", F).Reason);

    /// <summary>The engine has a time for its help. Without it, what the kernel can do alone is still done.</summary>
    [Theory]
    [InlineData("x^2", "1/3", null, CheckStatus.NotChecked, "the engine took too long to help: the engine finds no antiderivative")]
    [InlineData("x^2", "1/3 + 1/ln(0) * cos(+oo)", null, CheckStatus.NotChecked, "the engine took too long to help")]
    [InlineData("x^2", "1/3", "x^3/3", CheckStatus.Proved, "")]
    [InlineData("x^2", "2", null, CheckStatus.Refuted, "the integral is smaller, by the bounds of f")]
    public void TheEngineHasNoTime(string f, string value, string? F, CheckStatus status, string reason)
    {
        var result = AnswerCheck.IsDefiniteIntegral(f, "x", 0, 1, value, F is null ? null : (Entity)F, TimeSpan.Zero);
        output.WriteLine($"{result}");
        Assert.Equal(status, result.Status);
        Assert.StartsWith(reason, result.Reason);
    }

    /// <summary>A thread can be waited for no longer than 24 days. For erf(+oo) the engine is asked, and with no time it is not.</summary>
    [Fact]
    public void AnyLimitIsRead()
    {
        foreach (var limit in new[] { TimeSpan.MaxValue, TimeSpan.FromDays(30), TimeSpan.FromDays(24), Timeout.InfiniteTimeSpan })
        {
            Assert.Equal(CheckStatus.Proved, AnswerCheck.IsDefiniteIntegral("x^2", "x", 0, 1, "1/3", null, limit).Status);
            Assert.Equal(CheckStatus.ProvedInPart, AnswerCheck.IsDefiniteIntegral("1/2", "x", 0, 1, "erf(+oo) / 2", null, limit).Status);
        }
        foreach (var limit in new[] { TimeSpan.MinValue, TimeSpan.FromSeconds(-1), TimeSpan.Zero })
            Assert.Equal("the engine took too long to help", AnswerCheck.IsDefiniteIntegral("1/2", "x", 0, 1, "erf(+oo) / 2", null, limit).Reason);
    }

    /// <summary>The engine needs most of a minute for an antiderivative of the first one, and is stopped. For the factorial it needs some seconds, and does not look whether it has to stop.</summary>
    [Theory]
    [InlineData("sin(x)^3 * cos(2x)^4 * e^x * ln(1 + x^2)", "0.0022924712526222")]
    [InlineData("x^2", "(10^6)! * cos(+oo)")]
    public void TheEngineIsStopped(string f, string value)
        => Assert.StartsWith("the engine took too long to help", AnswerCheck.IsDefiniteIntegral(f, "x", 0, 1, value, null, TimeSpan.FromSeconds(1)).Reason);

    [Fact]
    public void ANumberWithTooManyDigits() => Assert.Equal("1.5E+100000 is too large or too small", Check("x", "0", "1", "1.5E+100000").Reason);

    /// <summary>All 8 digits are right. This is refuted for what the number stands for, and that is said.</summary>
    [Fact]
    public void ANumberWithFewDigits()
    {
        var result = Check("1/x", "1", "2", "0.69314718");
        Assert.Equal(CheckStatus.Refuted, result.Status);
        Assert.StartsWith("the integral of 1/x from 1 to 2 is between 0.6931471799306 and 0.6931471800694", result.Claim);
        Assert.Equal("the integral is F(b) - F(a), and that is larger; 0.69314718 has only 8 digits, and it is right here only if the integral is within 10^(-10) times its size", result.Reason);
    }

    /// <summary>The engine has 1/2 for the integral of e over e. As a number, e has another one.</summary>
    [Fact]
    public void ANumberIsNoVariable() => Assert.Equal("e is a number, and not a variable", AnswerCheck.IsDefiniteIntegral("e", "e", 0, 1, "1/2").Reason);

    /// <summary>Between two whole numbers there is no other one, and the integral is over all real numbers.</summary>
    [Fact]
    public void TheVariableIsAnyRealNumber()
        => Assert.Contains("which may change its value", AnswerCheck.IsDefiniteIntegral("x", (Entity.Variable)MathS.Var("x").WithCodomain(Domain.Integer), 0, 1, "1/2").Reason);

    [Fact]
    public void AnotherNameIsSaidInTheClaim()
        => Assert.Equal("the integral of x from 0 to 1 is 1/2. Here x stands for t", AnswerCheck.IsDefiniteIntegral("t", "t", 0, 1, "1/2").Claim);

    // Each has a value and a derivative for every real x, and the engine has the same values. So F(b) - F(a) is the integral of F'.
    private static readonly string[] Everywhere = ["x", "x^2", "x^3 - 2x", "sin(x)", "cos(2x)", "arctan(x)", "e^(-x)", "e^x", "sqrt(1 + x^2)", "ln(1 + x^2)", "1/(1 + x^2)", "x * e^x", "sin(x)^2", "1/(2 + sin(x))", "arctan(x/2)", "x/(4 + x^2)", "ln(2 + cos(x))"];
    private static readonly string[] Ends = ["-3", "-2", "-1", "-1/2", "0", "1/2", "1", "2", "3", "pi", "-pi/2", "sqrt(2)", "e"];

    // More of them, or others, with these two variables.
    private static int Setting(string name, int otherwise) => int.TryParse(Environment.GetEnvironmentVariable(name), out var value) ? value : otherwise;

    /// <summary>Half of the answers are wrong by a little. No wrong one is proved, and no right one is refuted.</summary>
    [Fact]
    public void RightAndWrongValues()
    {
        var (random, broken, statuses) = (new Random(Setting("CHECKING_SEED", 1)), new List<string>(), new Dictionary<(bool, CheckStatus), int>());
        for (var k = 0; k < Setting("CHECKING_INTEGRALS", 60); k++)
        {
            Entity u = Everywhere[random.Next(Everywhere.Length)], v = Everywhere[random.Next(Everywhere.Length)], a = Ends[random.Next(Ends.Length)], b = Ends[random.Next(Ends.Length)];
            var F = random.Next(3) switch { 0 => u + v, 1 => u * v, _ => u - 2 * v };
            // Such as "provided not 2 + cos(x) = 0", which is always so.
            var (f, value, isRight) = (F.Differentiate("x").Replace(part => part is Entity.Providedf(var bare, _) ? bare : part), F.Substitute("x", b) - F.Substitute("x", a), k % 2 == 0);
            if (!isRight) value += $"{(random.Next(2) == 0 ? "" : "-")}10^(-{random.Next(1, 40)})".ToEntity();
            var result = AnswerCheck.IsDefiniteIntegral(f, "x", a, b, value, random.Next(2) == 0 ? F : F + 1);
            var key = (isRight, result.Status);
            if (result.Status == CheckStatus.NotChecked) output.WriteLine($"{f} from {a} to {b}: {result.Reason}");
            statuses[key] = statuses.GetValueOrDefault(key) + 1;
            if (result.Status == (isRight ? CheckStatus.Refuted : CheckStatus.Proved) || result.Status == CheckStatus.ProvedInPart) broken.Add($"{f} from {a} to {b}, {value}: {result}");
        }
        output.WriteLine(string.Join("; ", statuses));
        Assert.Empty(broken);
        Assert.True(statuses.GetValueOrDefault((true, CheckStatus.Proved)) >= Setting("CHECKING_INTEGRALS", 60) / 3);
        Assert.True(statuses.GetValueOrDefault((false, CheckStatus.Refuted)) >= Setting("CHECKING_INTEGRALS", 60) / 3);
    }

    /// <summary>The kernel says on which side the integral is in words only, and these are read.</summary>
    [Fact]
    public void TheWordsOfTheKernel()
    {
        foreach (var F in new[] { Term.X * Term.X / 2, null })
        {
            Assert.Contains("larger", Assert.IsType<Finding.Refuted>(DefiniteIntegral.Is(Term.X, 0, 1, 0, F)).Reason);
            Assert.Contains("smaller", Assert.IsType<Finding.Refuted>(DefiniteIntegral.Is(Term.X, 0, 1, 1, F)).Reason);
        }
    }
}
