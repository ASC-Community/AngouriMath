//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Diagnostics;
using AngouriMath.Core;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Checking;

/// <summary>All that a check asks the engine to work out. No other file of this project does. A test holds on to that.</summary>
/// <remarks>
/// The engine rounds, and it can be wrong. So nothing that it works out may be a part of a claim that is proved or refuted, unless it is named there. This is what it is used for:
/// - <see cref="Value"/> is for <see cref="CheckStatus.CheckedByNumbers"/>, for what is named as left out, and for the text of such a number. Nothing is proved or refuted by it.
/// - <see cref="Antiderivative"/> and <see cref="Zeros"/> are a help for the kernel, which checks them. If they are wrong, less is proved, and nothing that is false.
/// - <see cref="WorkedOut"/> is the value of an answer with an infinity that <see cref="AnswerValue"/> has no rule for. Then the status is <see cref="CheckStatus.ProvedInPart"/> at most, and it is named as left out.
///
/// All that one check asks may take <see cref="Most"/> together. After that there is no answer to any question.
/// </remarks>
internal static class Engine
{
    // A thread can be waited for no longer than this, which is 24 days.
    private static readonly TimeSpan Longest = TimeSpan.FromMilliseconds(int.MaxValue - 1);

    [ThreadStatic] private static Stopwatch? clock;
    [ThreadStatic] private static TimeSpan? most;
    [ThreadStatic] private static CancellationToken stop;

    /// <summary>Called at the start of each check. In a browser the one before was on the same thread.</summary>
    public static void Begin(CancellationToken cancellationToken) => (clock, most, stop) = (null, null, cancellationToken);

    /// <summary>How long the engine may take for one check. Each check has a thread of its own, so this is not the one of another check. With 0 or less it is not asked.</summary>
    public static TimeSpan Most { get => most ?? TimeSpan.FromSeconds(10); set => most = value == Timeout.InfiniteTimeSpan || value > Longest ? Longest : value; }

    /// <summary>Whether a question had no answer, as there was no time left.</summary>
    public static bool IsLate => clock?.Elapsed >= Most;

    /// <summary>The number that the engine has for an entity, or null if it has none.</summary>
    public static Complex? Value(Entity e) => Ask(() => e.Evaled as Complex) is { IsFinite: true } value ? value : null;

    /// <summary>An antiderivative over the real numbers. It can still have an integral in it.</summary>
    public static Entity? Antiderivative(Entity f, Variable x) => OverTheReals(() => f.Integrate(x));

    /// <summary>Numbers x for which an entity is 0, over the real numbers. For those with a period the ones closest to 0 come first.</summary>
    public static IEnumerable<Entity> Zeros(Entity e, Variable x)
        => OverTheReals(() => Translation.PartsOf(e.SolveEquation(x)).OfType<Set.FiniteSet>().SelectMany(set => set.Elements).ToList()) is { } zeros ? zeros.SelectMany(OfEachPeriod) : [];

    // Such as 2 pi n, for a whole number n.
    private static IEnumerable<Entity> OfEachPeriod(Entity zero)
        => Translation.NamesIn(zero).ToList() is [var n] ? Enumerable.Range(0, 41).Select(k => Ask(() => zero.Substitute(n, k % 2 == 0 ? k / 2 : -(k + 1) / 2).Simplify())).OfType<Entity>() : [zero];

    /// <summary>What the engine makes of a number that is written as a longer expression.</summary>
    public static Entity? WorkedOut(Entity e) => OverTheReals(() => e.InnerSimplified);

    private static T? OverTheReals<T>(Func<T?> question) where T : class => Ask(() =>
    {
        using var _ = MathS.Settings.Codomain.Set(Domain.Real);
        return question();
    });

    // The engine looks at the token from time to time only, and in (10^7)! not at all. So its thread is not waited for.
    private static T? Ask<T>(Func<T?> question) where T : class
    {
        clock ??= new();
        if (IsLate) return null;
        var source = new CancellationTokenSource();
        clock.Start();
        try
        {
            return Alone.Do(() =>
            {
                MathS.Multithreading.SetLocalCancellationToken(source.Token);
                return question();
            // One more, as a part of a millisecond is not waited for. After this it is late.
            }, Most - clock.Elapsed + TimeSpan.FromMilliseconds(1), stop);
        }
        finally
        {
            clock.Stop();
            source.Cancel();
        }
    }
}
