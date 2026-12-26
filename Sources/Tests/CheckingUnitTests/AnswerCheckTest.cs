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

/// <summary>Claims, from the entity to the status.</summary>
public class AnswerCheckTest
{
    private static Checked Antiderivative(string F, string f) => AnswerCheck.IsAntiderivative(F, f, "x");
    private static Checked Equal(string left, string right) => AnswerCheck.AreEqual(left, right);

    [Theory]
    [InlineData("x^3/3 + C", "x^2")]
    [InlineData("ln(abs(x)) + C", "1/x")]
    [InlineData("x * ln(x) - x", "ln(x)")]
    [InlineData("arctan(x) + C_1", "1/(1 + x^2)")]
    [InlineData("x^2 + x", "2x + 1")]
    [InlineData("a_1 * x^2/2 + a * x", "a_1 * x + a")]
    public void Proved(string F, string f)
    {
        var result = Antiderivative(F, f);
        Assert.Equal((CheckStatus.Proved, ""), (result.Status, result.Reason));
        Assert.Empty(result.LeftOut);
    }

    /// <summary>The engine has other values than the kernel here, so these must never be called proved.</summary>
    [Theory]
    // False for x below 0: ln(1) = 0, and 2 ln(-1) = 2 pi i.
    [InlineData("ln(x^2)", "2 * ln(x)", "x < 0: the right side has no real value")]
    // False for x = -8: 2 and -2.
    [InlineData("(x^2)^(1/6)", "x^(1/3)", "x < 0: x ^ (1/3) is 0 or a real root")]
    // False for x = 0: 0 and 1.
    [InlineData("sgn(x)^2", "1", "x = 0: sgn(x) is 0 for 0")]
    // For x = 0 one side is pi/2, and the other has no value.
    [InlineData("arccotan(x)", "arctan(1/x)", "x = 0: arccotan(x) is pi/2 for 0")]
    // For x = 0 it is 0 + 1.
    [InlineData("1/ln(x) + 1", "(1 + ln(x))/ln(x)", "x = 0: 1 / ln(x) can be a real number though a part of it is infinite")]
    // False for x = 0: 0 and 1. The rest is 0, as the engine has 0 for ln(0) times 0, and 1 or -1, as it reads tanh(ln(0)) there.
    [InlineData("sgn(x)^2 + x * ln(e^ln(abs(x)))", "1 + x * ln(e^ln(abs(x)))", "x = 0: e ^ ln(abs(x)) can be a real number though a part of it is infinite")]
    [InlineData("sgn(x)^2 + (e^(-ln(abs(x))) + e^ln(abs(x)))/(e^(-ln(abs(x))) - e^ln(abs(x)))", "1 + (e^(-ln(abs(x))) + e^ln(abs(x)))/(e^(-ln(abs(x))) - e^ln(abs(x)))", "x = 0: e ^ ln(abs(x)) can be a real number though a part of it is infinite")]
    // The engine has no value for these at x = 0, but the table does not rely on that.
    [InlineData("sgn(x)^2 + x * ln(abs(x))", "1 + x * ln(abs(x))", "x = 0: x * ln(abs(x)) can be a real number though a part of it is infinite")]
    [InlineData("sgn(x)^2 + (ln(abs(x)) - ln(abs(x)))", "1 + (ln(abs(x)) - ln(abs(x)))", "x = 0: ln(abs(x)) - ln(abs(x)) can be a real number though a part of it is infinite")]
    [InlineData("sgn(x)^2 + 1/(ln(abs(x))/ln(abs(x)))", "1 + 1/(ln(abs(x))/ln(abs(x)))", "x = 0: ln(abs(x)) / ln(abs(x)) can be a real number though a part of it is infinite")]
    [InlineData("x + 0 * ln(x^2)", "x", "x = 0, and perhaps others: the right side has a value there, and the left side has none")]
    // False for x = -1: -pi^2 and pi^2.
    [InlineData("ln(x)^2", "abs(ln(x))^2", "x < 0: ln(x) ^ 2 can be a real number though a part of it is not real")]
    // False for x = -1 and y = -1: 2 pi i and 0.
    [InlineData("ln(x) + ln(y)", "ln(x * y)", "x < 0, y < 0: ln(x) + ln(y) can be a real number though a part of it is not real")]
    // True, but the kernel says nothing about x = -2.
    [InlineData("e^ln(x)", "x", "x < 0: e ^ ln(x) can be a real number though a part of it is not real")]
    // ln(1)/ln(-2) is 0 divided by a complex number.
    [InlineData("log(x, 1)", "0", "x < 0; x = 0: log(x, 1) can have a value for a number or a base that is not above 0")]
    [InlineData("log(x, x)", "1", "x < 0; x = 0: log(x, x) can have a value for a number or a base that is not above 0")]
    [InlineData("x^x", "e^(x * ln(x))", "x < 0; x = 0: x ^ x can have a value for a base that is not above 0")]
    public void ProvedInPartOnly(string left, string right, string leftOut)
    {
        var (result, other) = (Equal(left, right), Equal(right, left));
        Assert.Equal((CheckStatus.ProvedInPart, CheckStatus.ProvedInPart), (result.Status, other.Status));
        // Each part of the line has one reason, the first that is found. So the other way around it can be another one.
        Assert.Contains(leftOut, result.LeftOut);
        Assert.Contains(other.LeftOut, part => part.StartsWith(leftOut.Split(';', ':')[0]));
    }

    [Theory]
    // Over the complex numbers the engine gives this for 1/x. For x below 0 it is not real.
    [InlineData("ln(x)", "1/x", "x < 0: F has no real value")]
    [InlineData("x^(4/3)/(4/3)", "x^(1/3)", "x < 0; x = 0: x ^ (4/3) is 0 or a real root")]
    // The engine does not write that a is not 0.
    [InlineData("-cos(a_1 * x)/a_1", "sin(a_1 * x)", "x < 0, a = 0; x = 0, a = 0; x > 0, a = 0: F has no real value")]
    [InlineData("-cos(a_1 * x)/a_1", "sin(a_1 * x)", "x = 0, a = 0, and perhaps others: f has a value there, and F or its derivative by the rules has none")]
    // The derivative of the root is divided by 0 at 0, and at 1/2.
    [InlineData("2/3 * x * sqrt(x)", "sqrt(x)", "x = 0, and perhaps others: f has a value there, and F or its derivative by the rules has none")]
    [InlineData("-(1 - 4 x^2)^(3/2)/12", "x * sqrt(1 - 4 x^2)", "x = 1/2, and perhaps others: f has a value there, and F or its derivative by the rules has none")]
    [InlineData("x + 0 * sqrt(x - 5)", "1", "x = 0, and perhaps others: f has a value there, and F or its derivative by the rules has none")]
    // The zeros of a quadratic part, 30 and -7, are not among the numbers that are always tried. At the other one f has no value.
    [InlineData("x + 0/(x^2 - 23x - 210)", "1 + 0/(x + 7)", "x = 30, and perhaps others: f has a value there, and F or its derivative by the rules has none")]
    [InlineData("x + 0/(x^2 - 23x - 210)", "1 + 0/(x - 30)", "x = -7, and perhaps others: f has a value there, and F or its derivative by the rules has none")]
    [InlineData("ln(abs(x)) provided x > 5", "1/x", "whether the condition x > 5 is right")]
    public void AnAntiderivativeProvedInPart(string F, string f, string leftOut)
    {
        var result = Antiderivative(F, f);
        Assert.Equal(CheckStatus.ProvedInPart, result.Status);
        Assert.Contains(leftOut, result.LeftOut);
    }

    [Theory]
    [InlineData("x^3/3", "x^2 + 10^(-40)")]
    [InlineData("ln(x) + x * C", "1/x")]
    [InlineData("a_1 * x", "a")]
    [InlineData("arctan(x)", "-1/(1 + x^2)")]
    // The last x is not a constant of integration.
    [InlineData("x^2 + x", "2x")]
    public void Refuted(string F, string f) => Assert.Equal(CheckStatus.Refuted, Antiderivative(F, f).Status);

    /// <summary>The engine has no value for these, or has one that the kernel does not know. So it is not shown that they are wrong.</summary>
    [Theory]
    [InlineData("0^0")]
    [InlineData("1/0")]
    [InlineData("tan(pi/2)")]
    [InlineData("1/((-8)^(1/3) + 2)")]
    [InlineData("1/(cos(pi/7) - cos(2pi/7) + cos(3pi/7) - 1/2)")]
    public void AnAnswerWithoutAShownValueIsNotRefuted(string noValue)
    {
        foreach (var result in new[] { Equal(noValue, "5"), Equal($"x + {noValue}", "2x"), Antiderivative($"x^2 + {noValue}", "x"), Antiderivative($"{noValue} * x", "2") })
            Assert.Equal(CheckStatus.NotChecked, result.Status);
    }

    /// <summary>The engine has e^2/2 for the integral of e over e, and that is right. As numbers, e^2/2 has the derivative 0.</summary>
    [Theory]
    [InlineData("e", "e^2/2 + C")]
    [InlineData("pi", "pi^2/2 + C")]
    public void ANumberIsNoVariable(string x, string F)
    {
        Assert.Equal((CheckStatus.NotChecked, $"{x} is a number, and not a variable"), (AnswerCheck.IsAntiderivative(F, x, x).Status, AnswerCheck.IsAntiderivative(F, x, x).Reason));
        Assert.Equal($"{x} is a number, and not a variable", AnswerCheck.AreAllRealRoots($"{x} = 3", x, "{ 3 }").Reason);
        Assert.Equal($"{x} is a number, and not a variable", AnswerCheck.AreAllComplexRoots($"{x} = 3", x, "{ 3 }").Reason);
    }

    /// <summary>Without its condition the answer is false, but the engine did not say it without.</summary>
    [Fact]
    public void AnAnswerWithAConditionIsNotRefuted()
    {
        var result = Antiderivative("x provided sin(a) = 0", "e^(a * x)");
        Assert.Equal(CheckStatus.NotChecked, result.Status);
        Assert.StartsWith("without the condition sin(a) = 0 it is false", result.Reason);
        Assert.EndsWith(" have a value: F' = f, if sin(a) = 0", result.Claim);
    }

    [Fact]
    public void EachConditionIsNamedOnce()
    {
        Assert.Equal(["whether the condition sin(a) > 0 is right"], Equal("x provided sin(a) > 0", "x provided sin(a) > 0").LeftOut);
        Assert.Equal(["whether the condition sin(a) > 0 is right", "whether the condition cos(a) > 0 is right"], Equal("x provided sin(a) > 0", "x provided cos(a) > 0").LeftOut);
    }

    /// <summary>A secant is never 0, so its logarithm is not infinite.</summary>
    [Theory]
    [InlineData("sec(x)")]
    [InlineData("cosec(x)")]
    public void ASecantIsNotZero(string f) => Assert.Equal(CheckStatus.Proved, Equal($"ln(abs({f})) - ln(abs({f}))", $"0 * ln(abs({f}))").Status);

    /// <summary>For x = 10 the kernel finds no number for the left side, as it is too large. That does not say that there is none.</summary>
    [Fact]
    public void WhatIsOnlyTooLargeIsNotLeftOut() => Assert.Equal(CheckStatus.Proved, Equal("e^e^x / e^e^x", "1").Status);

    /// <summary>These use up a small stack, whatever comes first.</summary>
    [Fact]
    public void ALongSumEndsInAnAnswer()
    {
        var (ones, answers) = ((Entity)1, new List<Checked>());
        for (var k = 0; k < 20_000; k++) ones = new Sumf(ones, 1);
        var thread = new Thread(() => answers = [AnswerCheck.AreEqual(ones, 20_001), AnswerCheck.IsAntiderivative(ones + "C", 0, "x"), AnswerCheck.AreEqual("x", new Providedf("x", new Greaterf("a", ones)))], 1 << 20);
        thread.Start();
        thread.Join();
        Assert.Equal(3, answers.Count);
        Assert.All(answers, answer => Assert.Equal((CheckStatus.NotChecked, "it is nested too deeply"), (answer.Status, answer.Reason)));
    }

    /// <summary>The kernel says only in words that it has compared the two sides. If these words change, this fails.</summary>
    [Fact]
    public void WhatIsTooHardIsComparedAtPoints()
        => Assert.Equal(CheckStatus.CheckedByNumbers, Equal("arctan(x) + arctan(1/2)", "arctan((x + 1/2)/(1 - x/2)) + pi/2 * (sgn(x - 2) + 1)").Status);

    [Fact]
    public void NothingIsSaidWhereNothingHasAValue() => Assert.Equal(CheckStatus.NotChecked, Equal("sqrt(-1 - x^2)", "sqrt(-1 - x^2) + 1").Status);

    /// <summary>The claim is written from what the kernel got.</summary>
    [Fact]
    public void TheClaim()
    {
        Assert.Equal("for every real x, a, b for which F = x*a + x*b, its derivative F' by the rules and f = a + b have a value: F' = f. Here x stands for t, a stands for x, b stands for y_1",
            AnswerCheck.IsAntiderivative("t * x + t * y_1 + C", "x + y_1", "t").Claim);
        Assert.Equal("sqrt(2)*sqrt(3) = sqrt(6)", Equal("sqrt(2) * sqrt(3)", "sqrt(6)").Claim);
    }

    /// <summary>The engine's own answers, over the real numbers.</summary>
    [Theory]
    [InlineData("1 / x")]
    [InlineData("1 / (x^2 - 1)")]
    [InlineData("e^x * sin(x)")]
    [InlineData("tan(x)")]
    public void AnAnswerOfTheEngine(string f)
    {
        using var overTheReals = MathS.Settings.Codomain.Set(Domain.Real);
        Assert.Equal(CheckStatus.Proved, AnswerCheck.IsAntiderivative(f.ToEntity().Integrate("x"), f, "x").Status);
    }

    /// <summary>domain(e, D) has no value where that of e is not in D, and no rule says this. It is found outside of what becomes a term too: around "+ C" and "provided", and in a condition.</summary>
    [Theory]
    [InlineData("domain(x^2/2 + C, ZZ)", "x", "a part of the kind Sumf has the codomain Integer, which may change its value")]
    [InlineData("x^2/2 + domain(C, ZZ)", "x", "a part of the kind Variable has the codomain Integer, which may change its value")]
    [InlineData("domain(x^2/2 provided x > 0, ZZ)", "x", "a part of the kind Providedf has the codomain Integer, which may change its value")]
    [InlineData("x^2/2 provided domain(x > 0, ZZ)", "x", "a part of the kind Greaterf has the codomain Integer, which may change its value")]
    [InlineData("domain(x^2, QQ)/2", "x", "a part of the kind Powf has the codomain Rational, which may change its value")]
    [InlineData("x^2/2", "domain(x + 0, ZZ)", "a part of the kind Sumf has the codomain Integer, which may change its value")]
    [InlineData("2/3 * domain(sqrt(x), RR)^3", "sqrt(x)", "a part of the kind Powf has the codomain Real, which may change its value")]
    public void ACodomainIsRefused(string F, string f, string reason)
    {
        foreach (var result in new[] { Antiderivative(F, f), Equal(F, f), Equal(f, F) }) Assert.Equal((CheckStatus.NotChecked, "", reason), (result.Status, result.Claim, result.Reason));
    }

    [Fact]
    public void ACodomainThatChangesNothing() => Assert.Equal(CheckStatus.Proved, Antiderivative("domain(domain(x, RR)^2, CC)/2 + C", "domain(x, RR)").Status);

    /// <summary>All codomains around all kinds of nodes. Where the engine has another value than without the codomain, for one of these numbers, the entity must be refused, and also inside others.</summary>
    [Fact]
    public void ACodomainThatChangesAValueIsRefused()
    {
        var (changed, read) = (0, 0);
        static Entity Read(string text) => text.ToEntity();
        // Entity.Substitute does not find the variable in domain(a, D).
        static Entity Value(Entity e, string number) => e.Replace(part => part is Variable { Name: "a" } ? Read(number).WithCodomain(part.Codomain) : part).Evaled.WithCodomain(Domain.Any);
        foreach (var text in new[] { "2", "1/2", "1.1673039782614186842560458998548", "pi", "a", "a + 1", "1 - a", "2 * a", "a / 2", "a^2", "sqrt(a)", "ln(a)", "log(2, a)", "sin(a)", "arctan(a)", "abs(a)", "sgn(a)", "a mod 2", "Re(a)", "Im(sqrt(a))", "arg(a)",
            "a > 0", "a >= 1", "a < 1", "a <= 2", "a = 2", "not a > 0", "a > 0 and a < 2", "a > 1 or a < 0", "a provided a > 0", "{ a }", "a^2 = a" })
        foreach (var domain in Enum.GetValues<Domain>())
        {
            var (e, narrow) = (Read(text), Read(text).WithCodomain(domain));
            var changes = new[] { "-1", "1/2", "2", "1.1673039782614186842560458998548" }.Any(number => Value(e, number) != Value(narrow, number));
            var refused = new[] { narrow, new Entity.Providedf(narrow, true), new Entity.Providedf(1, narrow), new Entity.Set.FiniteSet(narrow) + 1, new Entity.Equalsf(narrow, 1), new Entity.Notf(narrow) }
                .SelectMany(all => new[] { AnswerCheck.AreEqual(all, 1), AnswerCheck.IsAntiderivative(all, 1, "x"), AnswerCheck.AreAllRealRoots(all, "x", new Entity.Set.FiniteSet()), AnswerCheck.AreAllRealRoots(new Entity.Equalsf("x", 1), "x", all) })
                .Select(result => result.Reason.Contains("which may change its value")).Distinct().Single();
            Assert.True(refused || !changes, $"{text} in {domain}");
            if (changes) changed++;
            if (!refused) read++;
        }
        Assert.True(changed > 100 && read > 50, $"{changed} {read}");
    }
}
