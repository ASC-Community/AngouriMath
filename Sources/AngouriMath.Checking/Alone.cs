//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Globalization;
using System.Runtime.ExceptionServices;
using AngouriMath.Convenience;

namespace AngouriMath.Checking;

/// <summary>Where each check is done: in a thread of its own, so that nothing of the caller can change it.</summary>
/// <remarks>
/// The settings of the engine, such as how many digits it has and which numbers it takes for 0, are the usual ones there, also if the caller has set others: they belong to the caller's flow, and a thread that is
/// started like this does not get them. It does not get the caller's cancellation token either.
/// And there is enough stack for all that <see cref="Translation.WhyNotRead"/> lets pass, however little the caller has left.
///
/// Whoever waits can stop waiting, by a token or after some time. Nothing in .NET can stop a thread, so that one goes on until it comes to its end.
///
/// In a browser .NET has one thread only. There everything is done on that of the caller, with its stack, and a question that has begun is not stopped.
/// </remarks>
internal static class Alone
{
    // Entities are nested up to 200 deep. 1 MB is enough for most of what is done with those.
    private const int BytesOfStack = 64 << 20;

    private static readonly bool HasThreads = !OperatingSystem.IsBrowser() && !OperatingSystem.IsWasi();

    /// <summary>Does a check. All that it asks the engine stops with the token too.</summary>
    public static Checked Do(Func<Checked> check, CancellationToken cancellationToken) => Do(() =>
    {
        Engine.Begin(cancellationToken);
        return check();
    }, Timeout.InfiniteTimeSpan, cancellationToken)!;

    /// <summary>The same for any question. If there is no answer in time, this is null.</summary>
    /// <param name="question">What is to be done.</param><param name="most">How long to wait for it.</param><param name="cancellationToken">Ends the waiting, by an <see cref="OperationCanceledException"/>.</param>
    /// <param name="withSettingsOfTheCaller">Whether the engine has the caller's settings. The question can set others, and the caller does not get those.</param>
    public static T? Do<T>(Func<T?> question, TimeSpan most, CancellationToken cancellationToken, bool withSettingsOfTheCaller = false) where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!HasThreads) return OnThisThread(question, withSettingsOfTheCaller);
        T? result = null;
        ExceptionDispatchInfo? error = null;
        var done = new SemaphoreSlim(0);
        var thread = new Thread(() =>
        {
            try { result = question(); }
            catch (Exception e) { error = ExceptionDispatchInfo.Capture(e); }
            finally { done.Release(); }
        }, BytesOfStack) { IsBackground = true, CurrentCulture = CultureInfo.InvariantCulture };
        if (withSettingsOfTheCaller) thread.Start();
        else thread.UnsafeStart();
        if (!done.Wait(most, cancellationToken)) return null;
        error?.Throw();
        return result;
    }

    /// <summary>The same without a thread. What the question sets, and what is set here, ends with it.</summary>
    internal static T? OnThisThread<T>(Func<T?> question, bool withSettingsOfTheCaller) where T : class
    {
        T? result = null;
        ExecutionContext.Run(ExecutionContext.Capture()!, _ =>
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            if (!withSettingsOfTheCaller) SetTheUsualSettings();
            result = question();
        }, null);
        return result;
    }

    // A test holds on to it that this is all of them.
    private static void SetTheUsualSettings()
    {
        MathS.Multithreading.SetLocalCancellationToken(default);
        Usual(MathS.Settings.ExplicitParsingOnly);
        Usual(MathS.Settings.UnicodeOutput);
        Usual(MathS.Settings.DowncastingEnabled);
        Usual(MathS.Settings.FloatToRationalIterCount);
        Usual(MathS.Settings.MaxAbsNumeratorOrDenominatorValue);
        Usual(MathS.Settings.PrecisionErrorCommon);
        Usual(MathS.Settings.PrecisionErrorZeroRange);
        Usual(MathS.Settings.AllowNewton);
        Usual(MathS.Settings.RefuseNonRealCompilation);
        Usual(MathS.Settings.ComplexityCriteria);
        Usual(MathS.Settings.NewtonSolver);
        Usual(MathS.Settings.MaxExpansionTermCount);
        Usual(MathS.Settings.DecimalPrecisionContext);
        Usual(MathS.Settings.Codomain);
        Usual(MathS.Settings.Budget);

        // Only if it is another one. To the engine a setting that was set back is not quite the same as one that nobody touched. Nothing is proved or refuted by that, see Engine.
        static void Usual<T>(Setting<T> setting) where T : notnull
        {
            if (!setting.Value.Equals(setting.Default)) setting.Set(setting.Default);
        }
    }
}
