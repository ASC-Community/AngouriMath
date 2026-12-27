//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using AngouriMath.Core;
using AngouriMath.Extensions;
using PeterO.Numbers;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Checking.Tests;

/// <summary>Answers that come with their check, as text and with the settings and the token of the caller.</summary>
public sealed class CheckedAnswersTest
{
    private static readonly Entity Quintic = "x^5 - x - 1 = 0";

    // Until this branch has https://github.com/asc-community/AngouriMath/pull/3228: before it, the engine's table of sines keeps the digits of the first caller, and here that can be a test with 20 of them.
    // With that change this constructor can go.
    static CheckedAnswersTest() => "sin(pi/3)".ToEntity().Simplify();

    /// <summary>The six examples of the readme. The text here is the text there.</summary>
    [Fact]
    public void TheReadmeShowsWhatIsPrinted()
    {
        var readme = File.ReadAllText(Path.Combine(ThisFolder(), "..", "..", "AngouriMath.Checking", "PackageReadme.md")).ReplaceLineEndings("\n");
        var examples = new Dictionary<string, CheckedAnswer>
        {
            ["\"x^2 - 2 = 0\".ToEntity().SolveChecked(\"x\")"] = "x^2 - 2 = 0".ToEntity().SolveChecked("x"),
            ["\"a*x = b\".ToEntity().SolveChecked(\"x\")"] = "a*x = b".ToEntity().SolveChecked("x"),
            ["\"1/(x^2 - 1)\".ToEntity().IntegrateChecked(\"x\")"] = "1/(x^2 - 1)".ToEntity().IntegrateChecked("x"),
            ["\"x^(1/3)\".ToEntity().IntegrateChecked(\"x\")"] = "x^(1/3)".ToEntity().IntegrateChecked("x"),
            ["\"e^(a*x)\".ToEntity().IntegrateChecked(\"x\", 0, 1)"] = "e^(a*x)".ToEntity().IntegrateChecked("x", 0, 1)
        };
        foreach (var (code, answer) in examples)
            Assert.Contains($"Console.WriteLine({code});\n// {$"{answer}".Replace("\n", "\n// ")}\n", readme);
        // The last one has ten numbers of 100 digits.
        Assert.Contains("Console.WriteLine(\"sin(x)*x = 3\".ToEntity().SolveChecked(\"x\"));\n", readme);
        Assert.Contains($"```\n{Regex.Replace($"{"sin(x)*x = 3".ToEntity().SolveChecked("x")}", @"(\.\d{4})\d{60,}", "$1...")}\n```", readme);

        static string ThisFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
    }

    [Theory]
    [InlineData("x^2 + 1 = 0", Domain.Real, "{  }\nProved: x^2 + 1 = 0 has no real roots")]
    [InlineData("x^2 + 1 = 0", Domain.Complex, "{ i, -i }\nProved: the complex roots of x^2 + 1 = 0 are exactly: 0 + sqrt(-1); 0 - sqrt(-1)")]
    [InlineData("ln(x) = 1", Domain.Real, "{ e }\nProved: the real solutions of ln(x) = 1 are exactly: exp(1)")]
    [InlineData("ln(x) = 1", Domain.Complex, "{ e }\nNotChecked: ln(x) is not made of letters, fractions and one square root")]
    public void OverTheRealNumbersUnlessTheCallerSaysSo(string equation, Domain domain, string text)
    {
        // The domain is the one of the call, and not a setting.
        foreach (var setting in new[] { Domain.Real, Domain.Complex })
        {
            using var _ = MathS.Settings.Codomain.Set(setting);
            Assert.Equal(text, $"{equation.ToEntity().SolveChecked("x", domain)}");
        }
        if (domain == Domain.Real) Assert.Equal(text, $"{equation.ToEntity().SolveChecked("x")}");
    }

    [Fact]
    public void NoOtherDomain() => Assert.Throws<ArgumentOutOfRangeException>(() => Quintic.SolveChecked("x", Domain.Integer));

    /// <summary>Over the complex numbers the engine has ln(x) for the first, a number for the second, and ln(e^x) for the last.</summary>
    [Fact]
    public void IntegralsAndSimplificationsAreOverTheRealNumbers()
    {
        Assert.Equal("ln(abs(x)) + C\nProved: for every real x for which F = ln(sqrt(x*x)), its derivative F' by the rules and f = 1/x have a value: F' = f", $"{"1/x".ToEntity().IntegrateChecked("x")}");
        Assert.Equal("integral(ln(x), x, -1, 1)", $"{"ln(x)".ToEntity().IntegrateChecked("x", -1, 1).Answer}");
        Assert.Equal("1 ^ 3 / 3 - 0 ^ 3 / 3\nProved: the integral of x*x from 0 to 1 is 1/3", $"{"x^2".ToEntity().IntegrateChecked("x", 0, 1)}");
        Assert.Equal("x\nProved: for every real x for which both sides have a value: ln(exp(x)) = x", $"{"ln(e^x)".ToEntity().SimplifyChecked()}");
    }

    /// <summary>Each status has a text that says how much is known.</summary>
    [Fact]
    public void TheTextOfEachStatus()
    {
        Assert.Equal("REFUTED, do not use this answer: why\n  what is false: a claim", $"{new Checked(CheckStatus.Refuted, "a claim", [], "why")}");
        Assert.Equal("NotChecked: why", $"{new Checked(CheckStatus.NotChecked, "", [], "why")}");
        Assert.Equal("NotChecked: why\n  not known: whether a claim\n  not covered: a = 0", $"{new Checked(CheckStatus.NotChecked, "a claim", ["a = 0"], "why")}");
        Assert.Equal("CheckedByNumbers, which is no proof: a claim\n  why there is no proof: why", $"{new Checked(CheckStatus.CheckedByNumbers, "a claim", [], "why")}");
        Assert.Equal("ProvedInPart: a claim\n  not covered: a = 0\n  not covered: a = 1", $"{new Checked(CheckStatus.ProvedInPart, "a claim", ["a = 0", "a = 1"], "")}");
        Assert.Equal("Proved: a claim", $"{new Checked(CheckStatus.Proved, "a claim", [], "")}");
    }

    /// <summary>The caller tells the engine to take 0.0001 for 0, and it loses the solution. The check has the usual settings, and finds it.</summary>
    [Fact]
    public void AWrongAnswerIsGivenAndRefuted()
    {
        using var _ = MathS.Settings.PrecisionErrorZeroRange.Set(EDecimal.FromString("0.0001"));
        Assert.Equal("{  }\nREFUTED, do not use this answer: exp(1/20000) is a solution too\n  what is false: ln(x) = 1/20000 has no real solutions", $"{"ln(x) = 1/20000".ToEntity().SolveChecked("x")}");
    }

    [Theory]
    [InlineData("x^x", "integral(x ^ x, x)\nNotChecked: the engine has no full answer: there is still an integral in it")]
    [InlineData("x + sin(x) = y", "{ x : x + sin(x) = y }\nNotChecked: the engine has no full answer: it gives the solutions by a condition only")]
    public void AnOpenAnswer(string question, string text)
    {
        var e = question.ToEntity();
        Assert.Equal(text, $"{(e is Equalsf ? e.SolveChecked("x") : e.IntegrateChecked("x"))}");
        if (e is not Equalsf) Assert.Equal("the engine has no full answer: there is still an integral in it", e.IntegrateChecked("x", 0, 1).Check.Reason);
    }

    /// <summary>A sum over the roots of x^3 + x + 1 is an answer, though those are given by a condition.</summary>
    [Fact]
    public void ASumOverRootsIsNotOpen()
        => Assert.Equal(CheckStatus.ProvedInPart, "x^2/(x^3 + x + 1)".ToEntity().IntegrateChecked("x", 0, "+oo").Check.Status);

    /// <summary>What the engine throws comes to the caller, as without a check.</summary>
    [Fact]
    public void AnExceptionOfTheEngine() => Assert.Throws<Core.Exceptions.SolveRequiresStatementException>(() => "x^2 - 2".ToEntity().SolveChecked("x"));

    [Fact]
    public void ATokenThatIsCancelledBefore()
    {
        var cancelled = new CancellationToken(true);
        Assert.Throws<OperationCanceledException>(() => Quintic.SolveChecked("x", cancellationToken: cancelled));
        Assert.Throws<OperationCanceledException>(() => "x".ToEntity().IntegrateChecked("x", cancelled));
        Assert.Throws<OperationCanceledException>(() => "x".ToEntity().IntegrateChecked("x", 0, 1, cancelled));
        Assert.Throws<OperationCanceledException>(() => "x".ToEntity().SimplifyChecked(cancelled));
        Assert.Throws<OperationCanceledException>(() => AnswerCheck.IsAntiderivative("x", "1", "x", cancelled));
        Assert.Throws<OperationCanceledException>(() => AnswerCheck.AreEqual("x", "x", cancelled));
        Assert.Throws<OperationCanceledException>(() => AnswerCheck.AreAllRealRoots(Quintic, "x", "{ 1 }", cancelled));
        Assert.Throws<OperationCanceledException>(() => AnswerCheck.AreAllComplexRoots(Quintic, "x", "{ 1 }", cancelled));
        Assert.Throws<OperationCanceledException>(() => AnswerCheck.IsDefiniteIntegral("x", "x", 0, 1, 1, cancellationToken: cancelled));
        // Nothing is begun.
        var begun = false;
        Assert.Throws<OperationCanceledException>(() => Alone.Do(() => $"{begun = true}", Timeout.InfiniteTimeSpan, cancelled));
        Thread.Sleep(50);
        Assert.False(begun);
    }

    /// <summary>The engine asks for the size of an expression, and never gets an answer. Without the token the caller would wait for ever.</summary>
    [Fact]
    public void ATokenThatIsCancelledWhileTheEngineWorks()
    {
        using var source = new CancellationTokenSource();
        using var never = new ManualResetEventSlim();
        using var _ = MathS.Settings.ComplexityCriteria.Set(e =>
        {
            source.Cancel();
            never.Wait();
            return 0;
        });
        Assert.Throws<OperationCanceledException>(() => "x + x".ToEntity().SimplifyChecked(source.Token));
        never.Set();
    }

    /// <summary>The engine gets the token, so its work ends too. If there is none, it has the one that the caller has set for it.</summary>
    [Fact]
    public void TheEngineSeesTheToken()
    {
        using var source = new CancellationTokenSource();
        using var ended = new ManualResetEventSlim();
        using var returned = new ManualResetEventSlim();
        Exception? ofTheEngine = null;
        Assert.Throws<OperationCanceledException>(() => CheckedAnswers.Ask(() =>
        {
            source.Cancel();
            ofTheEngine = Record.Exception(() => "x^2 + x".ToEntity().Simplify());
            ended.Set();
            // An answer that comes before the caller has noticed the token is given.
            returned.Wait();
            return "x";
        }, _ => AnswerCheck.NotChecked(""), Domain.Real, source.Token));
        ended.Wait();
        returned.Set();
        Assert.IsType<OperationCanceledException>(ofTheEngine);

        MathS.Multithreading.SetLocalCancellationToken(source.Token);
        try { Assert.Throws<OperationCanceledException>(() => "x^2 + x".ToEntity().SimplifyChecked()); }
        finally { MathS.Multithreading.SetLocalCancellationToken(default); }
    }

    /// <summary>The answer is not lost, and it is not called checked.</summary>
    [Fact]
    public void ATokenThatIsCancelledWhileTheKernelWorks()
    {
        using var source = new CancellationTokenSource();
        var answer = CheckedAnswers.Ask(() => "x", simpler =>
        {
            source.Cancel();
            return AnswerCheck.AreEqual("x", simpler, source.Token);
        }, Domain.Real, source.Token);
        Assert.Equal("x\nNotChecked: it was cancelled before the check was done", $"{answer}");
    }

    /// <summary>The help of the engine for a check ends with the token.</summary>
    [Fact]
    public void TheHelpOfTheEngineIsCancelled()
    {
        using var source = new CancellationTokenSource();
        using var ended = new ManualResetEventSlim();
        Entity? value = "0";
        Assert.Throws<OperationCanceledException>(() => Alone.Do(() =>
        {
            try
            {
                source.Cancel();
                value = Engine.Value("1 + 1");
                return AnswerCheck.NotChecked("");
            }
            finally { ended.Set(); }
        }, source.Token));
        ended.Wait();
        Assert.Equal("0", value);
    }

    /// <summary>Two callers at the same time, each with its own settings. The answers have these, both checks have the usual ones, and nothing is changed for the callers.</summary>
    [Fact]
    public void TwoCallersAtTheSameTime()
    {
        using var together = new Barrier(2);
        var checks = new Checked[2];
        var errors = new Exception?[2];
        var threads = new[] { 20, 50 }.Select((digits, k) => new Thread(() =>
        {
            try
            {
                var context = new EContext(digits, ERounding.HalfUp, -10000, 10000, false);
                using var token = new CancellationTokenSource();
                using var precision = MathS.Settings.DecimalPrecisionContext.Set(context);
                using var codomain = MathS.Settings.Codomain.Set(k == 0 ? Domain.Complex : Domain.Real);
                for (var i = 0; i < 20; i++)
                {
                    together.SignalAndWait();
                    var (answer, check) = Quintic.SolveChecked("x", cancellationToken: token.Token);
                    var root = Assert.IsAssignableFrom<Number.Real>(Assert.Single(Assert.IsType<Set.FiniteSet>(answer).Elements));
                    Assert.Equal(digits, root.EDecimal.Precision().ToInt32Checked());
                    Assert.Equal(CheckStatus.Proved, check.Status);
                    checks[k] = check;
                    Assert.Same(context, MathS.Settings.DecimalPrecisionContext.Value);
                    Assert.Equal(k == 0 ? Domain.Complex : Domain.Real, MathS.Settings.Codomain.Value);
                }
                // The token of the calls is not left for the engine.
                token.Cancel();
                Assert.Equal("2 * x", "x + x".ToEntity().Simplify());
            }
            catch (Exception e)
            {
                errors[k] = e;
                // The other one does not wait for this one then.
                together.RemoveParticipant();
            }
        })).ToList();
        foreach (var thread in threads) thread.Start();
        foreach (var thread in threads) thread.Join();
        Assert.All(errors, Assert.Null);
        Assert.Equal(checks[0].Claim, checks[1].Claim);
    }

    /// <summary>The caller can ask for fewer digits than the check needs. That is no reason to call the answer wrong. See <see cref="FewDigitsTest"/>.</summary>
    [Fact]
    public void FewDigits()
    {
        using var _ = MathS.Settings.DecimalPrecisionContext.Set(new EContext(8, ERounding.HalfUp, -10000, 10000, false));
        Assert.Equal("{ 1.1673040 }\nNotChecked: 1.1673040 has only 8 digits, and 11 are needed", $"{Quintic.SolveChecked("x")}");
    }

    /// <summary>With 256 KB the engine would use up the stack here, and that ends the process.</summary>
    [Fact]
    public void ALittleStackIsEnough()
    {
        var deep = Enumerable.Range(0, 150).Aggregate((Entity)"x", (e, _) => MathS.Sqrt(e));
        CheckedAnswer? answer = null;
        var thread = new Thread(() => answer = deep.SimplifyChecked(), 256 << 10);
        thread.Start();
        thread.Join();
        Assert.NotNull(answer);
    }

    /// <summary>In a browser there is no other thread. The check has the usual settings there too, and all of them: a new setting has to be added to the list.</summary>
    [Fact]
    public void WithoutAThread()
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        MathS.Multithreading.SetLocalCancellationToken(cancelled.Token);
        var (before, culture) = (CultureInfo.CurrentCulture, new CultureInfo("nl-NL"));
        try
        {
            CultureInfo.CurrentCulture = culture;
            using var a = MathS.Settings.ExplicitParsingOnly.Set(true);
            using var b = MathS.Settings.UnicodeOutput.Set(true);
            using var c = MathS.Settings.DowncastingEnabled.Set(false);
            using var d = MathS.Settings.FloatToRationalIterCount.Set(1);
            using var e = MathS.Settings.MaxAbsNumeratorOrDenominatorValue.Set(1);
            using var f = MathS.Settings.PrecisionErrorCommon.Set(1);
            using var g = MathS.Settings.PrecisionErrorZeroRange.Set(1);
            using var h = MathS.Settings.AllowNewton.Set(false);
            using var i = MathS.Settings.RefuseNonRealCompilation.Set(true);
            using var j = MathS.Settings.ComplexityCriteria.Set(_ => 1);
            using var k = MathS.Settings.NewtonSolver.Set(new() { Precision = 31 });
            using var l = MathS.Settings.MaxExpansionTermCount.Set(1);
            using var m = MathS.Settings.DecimalPrecisionContext.Set(EContext.Decimal32);
            using var n = MathS.Settings.Codomain.Set(Domain.Real);
            using var o = MathS.Settings.Budget.Set(new() { Steps = 1 });
            var here = Environment.CurrentManagedThreadId;

            Assert.All(Settings(), pair => Assert.NotEqual(pair.Default, pair.Value));
            Alone.OnThisThread(() =>
            {
                Assert.Equal(here, Environment.CurrentManagedThreadId);
                Assert.All(Settings(), pair => Assert.Equal(pair.Default, pair.Value));
                Assert.Equal(CultureInfo.InvariantCulture, CultureInfo.CurrentCulture);
                // The token of the caller is cancelled, and this looks at it.
                return "x^2 + x".ToEntity().Simplify();
            }, withSettingsOfTheCaller: false);
            Assert.All(Settings(), pair => Assert.NotEqual(pair.Default, pair.Value));
            Assert.Equal(culture, CultureInfo.CurrentCulture);
            Assert.Throws<OperationCanceledException>(() => "x^2 + x".ToEntity().Simplify());

            Alone.OnThisThread(() =>
            {
                Assert.All(Settings(), pair => Assert.NotEqual(pair.Default, pair.Value));
                MathS.Settings.Codomain.Set(Domain.Complex);
                return "";
            }, withSettingsOfTheCaller: true);
            Assert.Equal(Domain.Real, MathS.Settings.Codomain.Value);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
            MathS.Multithreading.SetLocalCancellationToken(default);
        }

        static IEnumerable<(object? Default, object? Value)> Settings() => typeof(MathS.Settings).GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(one => one.PropertyType.Name == "Setting`1").Select(one => (one.PropertyType.GetProperty("Default")!.GetValue(one.GetValue(null)), one.PropertyType.GetProperty("Value")!.GetValue(one.GetValue(null))));
    }

    /// <summary>If the caller has set nothing, nothing is set. The engine reads 10^(-20) as 0 if somebody sets the limit for 0, also if it is the usual one.</summary>
    [Fact]
    public void WithoutAThreadNothingIsSetAgain()
    {
        const string small = "0.00000000000000000001";
        Assert.NotEqual(0, Alone.OnThisThread(() => small.ToEntity(), withSettingsOfTheCaller: false));
        using var _ = MathS.Settings.PrecisionErrorZeroRange.Set(MathS.Settings.PrecisionErrorZeroRange.Default);
        Assert.Equal(0, small.ToEntity());
    }

    /// <summary>In a browser the check before was on the same thread. Its time and its limit are not those of the next one.</summary>
    [Fact]
    public void EachCheckBeginsAnew()
    {
        Engine.Begin(default);
        Engine.Most = TimeSpan.FromTicks(1);
        Engine.Value("1 + 1");
        Assert.True(Engine.IsLate);
        Assert.Null(Engine.Value("1 + 1"));
        Engine.Begin(default);
        Assert.Equal(TimeSpan.FromSeconds(10), Engine.Most);
        Engine.Most = TimeSpan.FromTicks(1);
        Assert.False(Engine.IsLate);
        Engine.Begin(default);
        Assert.Equal(2, Engine.Value("1 + 1"));
    }
}
