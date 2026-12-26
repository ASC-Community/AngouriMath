//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using static AngouriMath.Entity;

namespace AngouriMath.Checking;

/// <summary>An answer of the engine, and what its check says.</summary>
/// <param name="Answer">What the engine gives, unchanged. It is here also if the check says that it is wrong.</param>
/// <param name="Check">What is known about it. See <see cref="AnswerCheck"/> for what each status means.</param>
public sealed record CheckedAnswer(Entity Answer, Checked Check)
{
    /// <summary>The answer, and under it what its check says.</summary>
    public override string ToString() => $"{Answer}\n{Check}";
}

/// <summary>Methods that ask the engine and check its answer.</summary>
/// <remarks>
/// The engine is asked over the real numbers, as the claims of the kernel are about those. So an answer can be another one than that of the method without a check: x^2 + 1 = 0 has the solutions i and -i there, and none here.
///
/// All other settings of the caller are those of the engine, as for the methods without a check. They can change the answer, and how the question is read. The check does not use them. With a <see cref="MathS.Settings.DecimalPrecisionContext"/> of 20 digits a rounded
/// solution has 20 digits, and it is checked like any other. With fewer than 11 digits it can be <see cref="CheckStatus.NotChecked"/>, and the reason says how many it has.
/// If the caller sets few digits, the engine can give a number with more digits than are right. That one is refuted.
/// The engine still has one thing of a caller with other digits: its table of sines. So a later check can prove less, and never something false. https://github.com/asc-community/AngouriMath/pull/3228 changes that.
///
/// If the token is cancelled, the method returns at once. If the engine has no answer by then, there is an <see cref="OperationCanceledException"/>. If it has one, that is returned, and it is <see cref="CheckStatus.NotChecked"/>.
/// The work stops a little later: the engine looks at the token from time to time, and the kernel does not. An exception of the engine is not caught.
/// A token that is given here is used in place of one that was set with <see cref="MathS.Multithreading"/>. Without one here, the engine still looks at that one, and the check does not.
///
/// The engine works in another thread, which gets the settings with the caller's <see cref="ExecutionContext"/>. If its flow is suppressed, the engine has the usual settings.
///
/// In a browser .NET has one thread only. There nobody can cancel the token while the method works.
/// </remarks>
public static class CheckedAnswers
{
    /// <summary>Solves an equation for x, and checks that the solutions are right and that none is missing.</summary>
    /// <param name="equation">The equation.</param><param name="x">The variable.</param>
    /// <param name="domain">The real numbers, or <see cref="Domain.Complex"/>. Over the complex numbers only equations between polynomials can be checked.</param>
    /// <param name="cancellationToken">See <see cref="CheckedAnswers"/>.</param>
    public static CheckedAnswer SolveChecked(this Entity equation, Variable x, Domain domain = Domain.Real, CancellationToken cancellationToken = default)
        => domain is not (Domain.Real or Domain.Complex) ? throw new ArgumentOutOfRangeException(nameof(domain), domain, "An equation is solved over the real or the complex numbers.")
            : Ask(() => equation.Solve(x), answer => answer is not Set.FiniteSet && Has<Set.ConditionalSet>(answer) ? AnswerCheck.NotChecked("the engine has no full answer: it gives the solutions by a condition only")
                : domain == Domain.Real ? AnswerCheck.AreAllRealRoots(equation, x, answer, cancellationToken) : AnswerCheck.AreAllComplexRoots(equation, x, answer, cancellationToken), domain, cancellationToken);

    /// <summary>Finds an antiderivative of f, and checks that its derivative is f.</summary>
    /// <param name="f">The integrand.</param><param name="x">The variable.</param><param name="cancellationToken">See <see cref="CheckedAnswers"/>.</param>
    public static CheckedAnswer IntegrateChecked(this Entity f, Variable x, CancellationToken cancellationToken = default)
        => Ask(() => f.Integrate(x), F => Has<Integralf>(F) ? AnswerCheck.NotChecked(StillAnIntegral) : AnswerCheck.IsAntiderivative(F, f, x, cancellationToken), Domain.Real, cancellationToken);

    /// <summary>Finds the integral of f from one end to the other, and checks its value.</summary>
    /// <param name="f">The integrand.</param><param name="x">The variable.</param><param name="from">The first end.</param><param name="to">The other end. Both can be infinite.</param>
    /// <param name="cancellationToken">See <see cref="CheckedAnswers"/>.</param>
    public static CheckedAnswer IntegrateChecked(this Entity f, Variable x, Entity from, Entity to, CancellationToken cancellationToken = default)
        => Ask(() => f.Integrate(x, from, to), value => Has<Integralf>(value) ? AnswerCheck.NotChecked(StillAnIntegral) : AnswerCheck.IsDefiniteIntegral(f, x, from, to, value, cancellationToken: cancellationToken), Domain.Real, cancellationToken);

    /// <summary>Simplifies an expression, and checks that the result is equal to it.</summary>
    /// <param name="e">The expression.</param><param name="cancellationToken">See <see cref="CheckedAnswers"/>.</param>
    public static CheckedAnswer SimplifyChecked(this Entity e, CancellationToken cancellationToken = default)
        => Ask(() => e.Simplify(), simpler => AnswerCheck.AreEqual(e, simpler, cancellationToken), Domain.Real, cancellationToken);

    internal static CheckedAnswer Ask(Func<Entity> question, Func<Entity, Checked> check, Domain domain, CancellationToken cancellationToken)
    {
        var answer = Alone.Do(() =>
        {
            // Without a token here, the one that the caller has set for the engine is still there.
            if (cancellationToken.CanBeCanceled) MathS.Multithreading.SetLocalCancellationToken(cancellationToken);
            using var _ = MathS.Settings.Codomain.Set(domain);
            return question();
        }, Timeout.InfiniteTimeSpan, cancellationToken, withSettingsOfTheCaller: true)!;
        try { return new(answer, check(answer)); }
        catch (OperationCanceledException) { return new(answer, AnswerCheck.NotChecked("it was cancelled before the check was done")); }
    }

    private const string StillAnIntegral = "the engine has no full answer: there is still an integral in it";

    private static bool Has<T>(Entity answer) => Translation.PartsOf(answer).Any(part => part is T);
}
