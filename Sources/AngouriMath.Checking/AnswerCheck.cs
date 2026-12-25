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
    /// <summary>Not proved. The kernel compared both sides at some points, and they agree there.</summary>
    CheckedByNumbers,
    /// <summary>The claim is proved, but <see cref="Checked.LeftOut"/> says what it does not cover.</summary>
    ProvedInPart,
    /// <summary>The claim is proved, and no real number was found that it does not cover.</summary>
    Proved
}

/// <summary>An answer that was checked.</summary>
/// <param name="Status">What is known.</param>
/// <param name="Claim">What was checked, in full. It is written from what the kernel got, and not from the entities. Empty if no claim could be made.</param>
/// <param name="LeftOut">Where the engine has a value, or can have one, and the claim says nothing. Each part has one reason, and there can be more.</param>
/// <param name="Reason">Why it is not proved. Empty if it is.</param>
public sealed record Checked(CheckStatus Status, string Claim, IReadOnlyList<string> LeftOut, string Reason);

/// <summary>Turns an answer of the engine into a claim, and lets the kernel check it. The claim is about real numbers.</summary>
/// <remarks>
/// Theorem. If the status is <see cref="CheckStatus.Proved"/>, take any real numbers for the variables for which the engine has a real value for both sides.
/// Then these values are equal. For an antiderivative, take any real numbers for which it has one for F and f. Then F has a value in the kernel too, and
/// wherever F' by the rules has one, that is the derivative of F, and it is f.
/// Proof. Nothing is left out by <see cref="RealValues"/>. So where the engine has a real value, the term has one, and by rule 1 of <see cref="Translation"/>
/// it is the same. And the claim is proved about the terms. What the engine only rounds, such as e^(-10^6) to 0, counts as the number that is meant.
/// </remarks>
public static class AnswerCheck
{
    /// <summary>Checks that F' = f, where F' is the derivative by x.</summary>
    public static Checked IsAntiderivative(Entity F, Entity f, Variable x)
    {
        // The constant of integration has the derivative 0, and is one letter less.
        if (F is Sumf(var before, Variable c) && before.Vars.Concat(f.Vars).Append(x).All(v => v.Name != c.Name)) F = before;
        var (bare, condition) = WithoutCondition(F);
        var translation = new Translation(x, bare, f);
        if (translation.Of(bare) is not { } termOfF || translation.Of(f) is not { } termOff) return new(CheckStatus.NotChecked, "", [], translation.WhyNot!);
        var letters = string.Join(", ", translation.Letters.Prepend('x'));
        return Result(ForEveryX.IsAntiderivative(termOfF, termOff, null, translation.Letters),
            $"for every real {letters} for which F = {termOfF}, its derivative F' by the rules and f = {termOff} have a value: F' = f", translation, condition,
            () => LeftOut.Of(translation, x, (bare, termOfF, "F"), (f, termOff, "f"), isAntiderivative: true));
    }

    /// <summary>Checks that left = right.</summary>
    public static Checked AreEqual(Entity left, Entity right)
    {
        var ((a, one), (b, other)) = (WithoutCondition(left), WithoutCondition(right));
        // Which variable is the x of the kernel makes no difference to the claim.
        var x = a.Vars.Concat(b.Vars).OrderBy(v => v.Name != "x").ThenBy(v => v.Name, StringComparer.Ordinal).FirstOrDefault() ?? "x";
        var translation = new Translation(x, a, b);
        if (translation.Of(a) is not { } s || translation.Of(b) is not { } t) return new(CheckStatus.NotChecked, "", [], translation.WhyNot!);
        return Result(ForEveryX.AreEqual(s, t, translation.Letters),
            a.Vars.Concat(b.Vars).Any() ? $"for every real {string.Join(", ", translation.Letters.Prepend('x'))} for which both sides have a value: {s} = {t}" : $"{s} = {t}", translation, one ?? other,
            () => LeftOut.Of(translation, x, (a, s, "the left side"), (b, t, "the right side"), isAntiderivative: false));
    }

    // Without its condition an answer says more. So if that is proved, the answer is right where the condition holds.
    private static (Entity, Entity? Condition) WithoutCondition(Entity e) => e is Providedf(var bare, var condition) && bare is not Providedf ? (bare, condition) : (e, null);

    private static Checked Result(Finding finding, string claim, Translation translation, Entity? condition, Func<List<string>> leftOut)
    {
        if (translation.Meaning is { Length: > 0 } meaning) claim += $". Here {meaning}";
        if (finding is Finding.Refuted(var why))
            return condition is null ? new(CheckStatus.Refuted, claim, [], why) : new(CheckStatus.NotChecked, claim, [], $"without the condition {condition} it is false: {why}");
        var missing = leftOut();
        if (condition is not null) missing.Add($"whether the condition {condition} is right");
        return finding switch
        {
            Finding.Proved => new(missing.Count == 0 ? CheckStatus.Proved : CheckStatus.ProvedInPart, claim, missing, ""),
            // The kernel says in words only that it has compared the sides at some points. A test holds on to these words.
            Finding.Unknown(var reason) => new(reason.Contains("for which they differ") ? CheckStatus.CheckedByNumbers : CheckStatus.NotChecked, claim, missing, reason),
            _ => throw new InvalidOperationException($"A finding of an unknown kind: {finding}.")
        };
    }
}
