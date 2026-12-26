//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Globalization;
using System.Text.RegularExpressions;
using PeterO.Numbers;
using Xunit;

namespace AngouriMath.Checking.Tests;

/// <summary>A check does not depend on who asks: not on the settings of the engine, and not on how much stack is left.</summary>
public sealed class AloneTest
{
    /// <summary>Nothing that the engine works out may be a part of a claim without being named. So only one file may ask it, and that says what for.</summary>
    [Fact]
    public void OnlyOneFileAsksTheEngine()
    {
        var folder = Path.Combine(ThisFolder(), "..", "..", "AngouriMath.Checking");
        var asks = new Regex(@"\.(InnerSimplified|Evaled|Simplify|EvalNumerical|EvalBoolean|Integrate|Differentiate|Solve|SolveEquation|Limit|Expand|Factorize|EvaluableNumerical|Compile)\b");
        var found = Directory.GetFiles(folder, "*.cs").SelectMany(file => File.ReadLines(file).Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal) && asks.IsMatch(line)).Select(_ => Path.GetFileName(file))).Distinct();
        // And one that asks for an answer: the claim is about that, and about nothing else that is worked out.
        Assert.Empty(found.Except(["Engine.cs", "CheckedAnswers.cs"]));
        Assert.True(File.Exists(Path.Combine(folder, "AnswerCheck.cs")));

        static string ThisFolder([System.Runtime.CompilerServices.CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
    }

    [Fact]
    public void TheCallersSettingsChangeNothing()
    {
        var questions = Questions().ToList();
        var usual = questions.Select(ask => ask()).ToList();
        using var zero = MathS.Settings.PrecisionErrorZeroRange.Set(EDecimal.FromString("0.0001"));
        using var digits = MathS.Settings.DecimalPrecisionContext.Set(new EContext(8, ERounding.HalfUp, -10000, 10000, false));
        using var downcasting = MathS.Settings.DowncastingEnabled.Set(false);
        using var codomain = MathS.Settings.Codomain.Set(Core.Domain.Real);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        MathS.Multithreading.SetLocalCancellationToken(cancelled.Token);
        try { Assert.Equal(usual, questions.Select(ask => ask())); }
        finally { MathS.Multithreading.SetLocalCancellationToken(default); }
    }

    /// <summary>The way with a thread. A program can end while a check still works. And texts are written as everywhere else, with a point in 1.5.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheThread(bool withSettingsOfTheCaller)
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-NL");
        try { Assert.Equal("True 1.5", Alone.Do(() => $"{Thread.CurrentThread.IsBackground} {1.5}", Timeout.InfiniteTimeSpan, default, withSettingsOfTheCaller)); }
        finally { CultureInfo.CurrentCulture = before; }
    }

    /// <summary>In 256 KB the engine would use up the stack, and that ends the process. All of these are as deep as <see cref="Translation.WhyNotRead"/> allows, or nearly.</summary>
    [Fact]
    public void ALittleStackIsEnough()
    {
        var questions = Kinds.SelectMany(kind => Deep(195, kind)).ToList();
        var usual = questions.Select(ask => ask()).ToList();
        var there = new List<string>();
        var thread = new Thread(() => there.AddRange(questions.Select(ask => ask())), 256 << 10);
        thread.Start();
        thread.Join();
        Assert.Equal(usual, there);
        // And the check has enough of it for these.
        Assert.All(Deep(195, e => e + 1), ask => Assert.DoesNotContain("too deeply", ask()));
    }

    private static string Text(Checked result) => $"{result.Status} | {result.Claim} | {string.Join("; ", result.LeftOut)} | {result.Reason}";

    private static IEnumerable<Func<string>> Questions()
    {
        foreach (var (F, f) in new (Entity, Entity)[] { ("x^3/3", "x^2"), ("ln(abs(x))", "1/x"), ("0.33333333 * x^3", "x^2"), ("x^2 * ln(x)", "2 * x * ln(x)") }) yield return () => Text(AnswerCheck.IsAntiderivative(F, f, "x"));
        foreach (var (a, b) in new (Entity, Entity)[] { ("(x + 1)^2", "x^2 + 2x + 1"), ("0.333333333333 * x", "x/3"), ("arccot(x)", "arctan(1/x)") }) yield return () => Text(AnswerCheck.AreEqual(a, b));
        foreach (var (equation, answer) in new (Entity, Entity)[] { ("x^2 = 2", "{ sqrt(2), -sqrt(2) }"), ("x^5 - x - 1 = 0", "{ 1.16730397826141868425604589985 }"), ("x^3 = -2", "{ (-2)^(1/3) }"), ("a * x = b", "{ b / a }"),
            ("ln(x) = 1", "{ e }"), ("sqrt(x + 1) = x - 1", "{ 3, 0 }"), ("1/x^5 = 1 + 1/x", "{ 0.856674883854502874852324815311 }"), ("x * e^x = 1", "{ lambertw(1) }"), ("ln(x) + ln(x + 1) = 0", "{ (-1 + sqrt(5))/2 }") })
            yield return () => Text(AnswerCheck.AreAllRealRoots(equation, "x", answer));
        foreach (var (equation, answer) in new (Entity, Entity)[] { ("x^4 = -4", "{ 1 + i, 1 - i, -1 + i, -1 - i }"), ("x^4 = -1", "{ (-1)^(1/4), i * (-1)^(1/4), -(-1)^(1/4), -i * (-1)^(1/4) }") })
            yield return () => Text(AnswerCheck.AreAllComplexRoots(equation, "x", answer));
        foreach (var (f, value) in new (Entity, Entity)[] { ("x^2", "1/3"), ("x^2", "0.333334123451234 * 1"), ("x^2", "1/3 + 0.00005"), ("1/(1 + x)", "0.693147180559945"), ("1/sqrt(x)", "2 + 1/ln(0)"), ("1/sqrt(x)", "2 + erf(+oo) - 1"), ("x", "1/2 provided erf(20) in {1}") })
            yield return () => Text(AnswerCheck.IsDefiniteIntegral(f, "x", 0, 1, value));
    }

    private static readonly Func<Entity, Entity>[] Kinds =
        [MathS.Sin, MathS.Arctan, MathS.Abs, MathS.Sqrt, MathS.Ln, e => 1 / (1 + e), e => MathS.Pow(MathS.e, e), e => -e, e => e + 1, e => MathS.Pow(e, 2)];

    private static IEnumerable<Func<string>> Deep(int depth, Func<Entity, Entity> kind)
    {
        Entity Nested(Entity inside) => Enumerable.Range(0, depth).Aggregate(inside, (e, _) => kind(e));
        var (ofX, number) = (Nested("x"), Nested(2));
        yield return () => Text(AnswerCheck.IsAntiderivative(ofX, "x", "x"));
        yield return () => Text(AnswerCheck.AreEqual(ofX, "x"));
        // Not in the answer: the engine works out each element of a list when that is made.
        yield return () => Text(AnswerCheck.AreAllRealRoots(MathS.Equality("x", number), "x", MathS.Sets.Finite(2)));
        yield return () => Text(AnswerCheck.AreAllRealRoots(MathS.Equality(ofX, 1), "x", MathS.Sets.Finite(2)));
        yield return () => Text(AnswerCheck.AreAllComplexRoots(MathS.Equality("x", number), "x", MathS.Sets.Finite(2)));
        foreach (var value in new[] { number, number + 1 / MathS.Ln(0) }) yield return () => Text(AnswerCheck.IsDefiniteIntegral("x", "x", 0, 1, value));
        yield return () => Text(AnswerCheck.IsDefiniteIntegral(ofX, "x", 0, 1, 1));
        // Here the engine is asked for an antiderivative, and for the value of the answer. Others take it too long.
        if (kind != MathS.Sqrt && kind != MathS.Sin) yield break;
        var less = Enumerable.Range(0, 40).Aggregate((Entity)"x", (e, _) => kind(e));
        yield return () => Text(AnswerCheck.IsDefiniteIntegral(less, "x", 0, 1, 2));
        yield return () => Text(AnswerCheck.IsDefiniteIntegral("x", "x", 0, 1, less.Substitute("x", 2) + MathS.Cos(Entity.Number.Real.PositiveInfinity)));
    }
}
