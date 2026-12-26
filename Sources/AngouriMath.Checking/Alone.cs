//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Globalization;
using System.Runtime.ExceptionServices;

namespace AngouriMath.Checking;

/// <summary>Where each check is done: in a thread of its own, so that nothing of the caller can change it.</summary>
/// <remarks>
/// The settings of the engine, such as how many digits it has and which numbers it takes for 0, are the usual ones there, also if the caller has set others: they belong to the caller's flow, and a thread that is
/// started like this does not get them. It does not get the caller's cancellation token either.
/// And there is enough stack for all that <see cref="Translation.WhyNotRead"/> lets pass, however little the caller has left.
/// </remarks>
internal static class Alone
{
    // Entities are nested up to 200 deep. 1 MB is enough for most of what is done with those.
    private const int BytesOfStack = 64 << 20;

    public static Checked Do(Func<Checked> check) => Do(check, Timeout.InfiniteTimeSpan)!;

    /// <summary>The same for any question. If there is no answer in time, this is null, and the thread goes on until it comes to its end.</summary>
    public static T? Do<T>(Func<T?> question, TimeSpan most) where T : class
    {
        T? result = null;
        ExceptionDispatchInfo? error = null;
        var thread = new Thread(() =>
        {
            try { result = question(); }
            catch (Exception e) { error = ExceptionDispatchInfo.Capture(e); }
        }, BytesOfStack) { IsBackground = true, CurrentCulture = CultureInfo.InvariantCulture };
        thread.UnsafeStart();
        if (!thread.Join(most)) return null;
        error?.Throw();
        return result;
    }
}
