//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//
namespace AngouriMath.Kernel;

/// <summary>Checks claims about integrals from a to b with letters, such as: for every real c, the integral of c x from 0 to 1 is c/2.</summary>
public static class IntegralWithLetters
{
    /// <summary>Whether the integral of f by x from a to b is the value, for all real numbers for the letters for which the conditions hold.</summary>
    /// <remarks>
    /// Theorem. Let these be true for each choice of numbers for the letters for which all conditions hold: a, b and the value have a value. F and f have one for every x from a to b, both ends included.
    /// The derivative D of F by the rules has one for all of these x but finitely many, and D = f wherever all three have one. And F(b) - F(a) is the value. Then the claim is true.
    /// Proof. Take one such choice. Then all of it is about numbers, and this is the theorem of <see cref="DefiniteIntegral"/>, without its limits. For a = b, both sides are 0.
    /// That all of it has a value is shown by <see cref="LineWithLetters"/>. For D = f and for the last equation, <see cref="ForEveryX"/> is asked. It also finds numbers for which the conditions hold,
    /// so nothing is proved about conditions that never do.
    /// </remarks>
    public static Finding Is(Term f, IntegralEnd a, IntegralEnd b, Term value, Term? F, string letters, params TermCondition[] conditions)
    {
        if (a.Number is not { } from || b.Number is not { } to) return new Finding.Unknown("with letters, both ends have to be numbers for now");
        if (F is null || Derivative.Of(F) is not { } slope) return new Finding.Unknown(F is null ? "with letters, this can only be proved with an antiderivative" : "it is nested too deeply");
        if (ForEveryX.IsAntiderivative(F, f, null, letters, conditions) is not Finding.Proved and var finding)
            return new Finding.Unknown(finding is Finding.Refuted(var example) ? $"F' = f is false for the antiderivative F that was given: {example}" : $"F' = f is not proved for the antiderivative F that was given: {((Finding.Unknown)finding).Reason}");
        if (LineWithLetters.WhyNotShown(from, to, value, F, f, slope, ForEveryX.Names(letters, conditions), conditions) is { } whyNot) return new Finding.Unknown($"{whyNot}, for all letters and every x from a to b");
        return ForEveryX.AreEqual(F.At(to) - F.At(from), value, 0, "F(b) - F(a) is", "the claimed value is", letters, conditions, withX: false);
    }
}
