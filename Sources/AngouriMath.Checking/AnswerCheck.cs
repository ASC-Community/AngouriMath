//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Kernel;
using static AngouriMath.Entity;

namespace AngouriMath.Checking;

/// <summary>What is known about an answer.</summary>
public enum CheckStatus
{
    /// <summary>The kernel proved that it is false.</summary>
    Refuted,
    /// <summary>No claim could be made, or nothing is known about it.</summary>
    NotChecked,
    /// <summary>Not proved. It was compared by numbers only: two sides at some points, or rounded solutions with the equation. No difference was found.</summary>
    CheckedByNumbers,
    /// <summary>The claim is proved, but <see cref="Checked.LeftOut"/> says what it does not cover.</summary>
    ProvedInPart,
    /// <summary>The claim is proved, and no real number was found that it does not cover.</summary>
    Proved
}

/// <summary>What the check of an answer says.</summary>
/// <param name="Status">What is known.</param>
/// <param name="Claim">What was checked, in full. It is written from what the kernel got, and not from the entities. Empty if no claim could be made.</param>
/// <param name="LeftOut">Where the engine has a value, or can have one, and the claim says nothing. Each part has one reason, and there can be more.</param>
/// <param name="Reason">Why it is not proved. Empty if it is.</param>
public sealed record Checked(CheckStatus Status, string Claim, IReadOnlyList<string> LeftOut, string Reason)
{
    /// <summary>All of it as text. A reason can have letters in it that only the claim explains, so both are there.</summary>
    public override string ToString()
    {
        var (first, more) = Status switch
        {
            CheckStatus.Refuted => ($"REFUTED, do not use this answer: {Reason}", $"what is false: {Claim}"),
            CheckStatus.NotChecked => ($"NotChecked: {Reason}", Claim == "" ? "" : $"not known: whether {Claim}"),
            CheckStatus.CheckedByNumbers => ($"CheckedByNumbers, which is no proof: {Claim}", $"why there is no proof: {Reason}"),
            _ => ($"{Status}: {Claim}", "")
        };
        return string.Join("\n  ", LeftOut.Select(part => $"not covered: {part}").Prepend(more).Where(line => line != "").Prepend(first));
    }
}

/// <summary>Turns an answer of the engine into a claim, and lets the kernel check it. The claim is about real numbers, but for <see cref="AreAllComplexRoots"/>.</summary>
/// <remarks>
/// Theorem. If the status is <see cref="CheckStatus.Proved"/>, take any real numbers for the variables for which the engine has a real value for both sides.
/// Then these values are equal. For an antiderivative, take any real numbers for which it has one for F and f. Then F has a value in the kernel too, and
/// wherever F' by the rules has one, that is the derivative of F, and it is f.
/// Proof. Nothing is left out by <see cref="RealValues"/>. So where the engine has a real value, the term has one, and by rule 1 of <see cref="Translation"/>
/// it is the same. And the claim is proved about the terms. What the engine only rounds counts as the number that is meant, such as 0 for e^(-10^6), or for a difference of two long numbers.
/// Theorem. If the status is <see cref="CheckStatus.Refuted"/>, the reason names real numbers for the variables, if there are any, for which the engine has a real value for both sides, and these are not equal.
/// For an antiderivative, F has a value and a derivative there, and that is not f.
/// Proof. The kernel shows that the terms have these values, and by rule 1 the engine has the same ones. So an answer that is not shown to have a value is not refuted.
///
/// If the token of a check is cancelled, there is an <see cref="OperationCanceledException"/> at once. The kernel counts its work and does not look at the token, so it goes on in the background, for some seconds at most.
/// </remarks>
public static partial class AnswerCheck
{
    /// <summary>Checks that F' = f, where F' is the derivative by x.</summary>
    public static Checked IsAntiderivative(Entity F, Entity f, Variable x, CancellationToken cancellationToken = default) => Alone.Do(() => CheckAntiderivative(F, f, x), cancellationToken);

    private static Checked CheckAntiderivative(Entity F, Entity f, Variable x)
    {
        if ((WhyNoVariable(x) ?? Translation.WhyNotRead(F, f)) is { } why) return NotChecked(why);
        // The constant of integration has the derivative 0, and is one letter less.
        if (F is Sumf(var before, Variable c) && c.Name != x.Name && !Translation.NamesIn(before, f).Contains(c.Name)) F = before;
        var (bare, condition) = WithoutCondition(F);
        var translation = new Translation(x.Name, bare, f);
        if (translation.Of(bare) is not { } termOfF || translation.Of(f) is not { } termOff) return NotChecked(translation.WhyNot!);
        var letters = string.Join(", ", translation.Letters.Prepend('x'));
        return Result(ForEveryX.IsAntiderivative(termOfF, termOff, null, translation.Letters),
            $"for every real {letters} for which F = {termOfF}, its derivative F' by the rules and f = {termOff} have a value: F' = f", translation, [condition],
            () => LeftOut.Of(translation, x.Name, (bare, termOfF, "F"), (f, termOff, "f"), isAntiderivative: true));
    }

    /// <summary>Checks that left = right.</summary>
    public static Checked AreEqual(Entity left, Entity right, CancellationToken cancellationToken = default) => Alone.Do(() => CheckEqual(left, right), cancellationToken);

    private static Checked CheckEqual(Entity left, Entity right)
    {
        if (Translation.WhyNotRead(left, right) is { } why) return NotChecked(why);
        var ((a, one), (b, other)) = (WithoutCondition(left), WithoutCondition(right));
        // Which variable is the x of the kernel makes no difference to the claim.
        var names = Translation.NamesIn(a, b);
        var x = names.OrderBy(name => name != "x").ThenBy(name => name, StringComparer.Ordinal).FirstOrDefault() ?? "x";
        var translation = new Translation(x, a, b);
        if (translation.Of(a) is not { } s || translation.Of(b) is not { } t) return NotChecked(translation.WhyNot!);
        return Result(ForEveryX.AreEqual(s, t, translation.Letters),
            names.Count > 0 ? $"for every real {string.Join(", ", translation.Letters.Prepend('x'))} for which both sides have a value: {s} = {t}" : $"{s} = {t}", translation, [one, other],
            () => LeftOut.Of(translation, x, (a, s, "the left side"), (b, t, "the right side"), isAntiderivative: false));
    }

    // The engine integrates over e too, and can solve for pi. In what it gives, that name is the variable, and here it is a number.
    private static string? WhyNoVariable(Variable x) => x is Variable.Constant ? $"{x} is a number, and not a variable" : null;

    internal static Checked NotChecked(string why) => new(CheckStatus.NotChecked, "", [], why);

    // Without its condition an answer says more. So if that is proved, the answer is right where the condition holds.
    internal static (Entity, Entity? Condition) WithoutCondition(Entity e) => e is Providedf(var bare, var condition) && bare is not Providedf ? (bare, condition) : (e, null);

    /// <summary>The one place that says which letter is which variable. A claim, and all that is said next to it, has the letters of the kernel. A reason without a claim has the user's names.</summary>
    private static Checked InLetters(Checked result, Translation translation)
        => result.Claim == "" || translation.Meaning == "" ? result : result with { Claim = $"{result.Claim}. Here {translation.Meaning}" };

    private static Checked Result(Finding finding, string claim, Translation translation, Entity?[] allConditions, Func<List<string>> leftOut)
        => InLetters(WithoutMeaning(finding, claim, translation, allConditions, leftOut), translation);

    private static Checked WithoutMeaning(Finding finding, string claim, Translation translation, Entity?[] allConditions, Func<List<string>> leftOut)
    {
        var conditions = allConditions.OfType<Entity>().Select(translation.TextOf).Distinct().ToList();
        if (finding is Finding.Refuted(var why))
            return string.Join(" and ", conditions) is not "" and var condition ? new(CheckStatus.NotChecked, $"{claim}, if {condition}", [], $"without the condition {condition} it is false: {why}") : new(CheckStatus.Refuted, claim, [], why);
        var missing = leftOut();
        missing.AddRange(conditions.Select(condition => $"whether the condition {condition} is right"));
        return finding switch
        {
            Finding.Proved => new(missing.Count == 0 ? CheckStatus.Proved : CheckStatus.ProvedInPart, claim, missing, ""),
            // The kernel says in words only that it has compared the sides at some points. A test holds on to these words.
            Finding.Unknown(var reason) => new(reason.Contains("for which they differ") ? CheckStatus.CheckedByNumbers : CheckStatus.NotChecked, claim, missing, reason),
            _ => throw new InvalidOperationException($"A finding of an unknown kind: {finding}.")
        };
    }
}
