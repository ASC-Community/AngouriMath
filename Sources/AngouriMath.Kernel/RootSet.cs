//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Kernel;

/// <summary>What a check found out about a claim.</summary>
public abstract record Finding
{
    private Finding() { }

    /// <summary>The claim is true, by the theorem named at the check.</summary>
    public sealed record Proved : Finding;

    /// <summary>The claim is false, for this reason.</summary>
    public sealed record Refuted(string Reason) : Finding;
}

/// <summary>Checks a claimed solution set of the equation p(x) = 0.</summary>
public static class RootSet
{
    /// <summary>Whether the claimed numbers are complex roots of p, and all of them.</summary>
    /// <remarks>
    /// Theorem. Let p be a polynomial that is not 0, with k different complex roots. If k different numbers are roots of p, there is no
    /// other root. Each hypothesis is decided exactly, so this check always gives an answer.
    /// </remarks>
    public static Finding CheckComplex(Polynomial p, IEnumerable<QuadraticNumber> claimed) => Check(p, claimed, p => p.CountDifferentRoots(), "");

    /// <summary>Whether the claimed numbers are real roots of p, and all of them.</summary>
    /// <remarks>The same theorem, with "real" for "complex": k real numbers that are roots are all of the k real roots.</remarks>
    public static Finding CheckReal(Polynomial p, IEnumerable<QuadraticNumber> claimed)
    {
        var numbers = claimed.ToList();
        foreach (var x in numbers)
            if (!x.IsReal) return new Finding.Refuted($"{x} is not real");
        return Check(p, numbers, p => p.CountDifferentRealRoots(), "real ");
    }

    private static Finding Check(Polynomial p, IEnumerable<QuadraticNumber> claimed, Func<Polynomial, int> countRoots, string kind)
    {
        if (p.IsZero) return new Finding.Refuted($"every {kind}number is a root of the zero polynomial");

        // A set: a number that is written twice counts once.
        var different = claimed.ToHashSet();
        foreach (var x in different)
            if (!p.IsZeroAt(x)) return new Finding.Refuted($"{x} is not a root");

        var count = countRoots(p);
        return different.Count == count ? new Finding.Proved() : new Finding.Refuted($"there are {count} different {kind}roots, and {different.Count} are given");
    }
}
