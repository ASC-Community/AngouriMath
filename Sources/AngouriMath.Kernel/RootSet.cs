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

    /// <summary>Neither is shown, for this reason.</summary>
    public sealed record Unknown(string Reason) : Finding;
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

    /// <summary>
    /// Whether each interval holds exactly one real root of p, no two overlap, each number is a real root of p and in none of the intervals,
    /// and p has no other real roots.
    /// </summary>
    /// <remarks>
    /// This can state the real roots of every polynomial, also those that have no formula. Intervals that do not overlap hold different
    /// roots, and none of these is one of the numbers. So if there are as many intervals and numbers as different real roots, there is no other.
    /// </remarks>
    public static Finding CheckRealIntervals(Polynomial p, IEnumerable<Interval> claimed, params IEnumerable<QuadraticNumber> numbers)
    {
        if (p.IsZero) return new Finding.Refuted("every real number is a root of the zero polynomial");
        var (different, exact) = (claimed.ToHashSet(), numbers.ToHashSet());
        foreach (var x in exact)
            if (!x.IsReal || !p.IsZeroAt(x)) return new Finding.Refuted($"{x} is not {(x.IsReal ? "a root" : "real")}");
        foreach (var one in different)
            if (one.From > one.To) return new Finding.Refuted($"{one.From} is above {one.To}");
        // Counting takes longest where an end is a root. If no two overlap, there are few of those, so this comes before the counting.
        foreach (var one in different)
            foreach (var other in different)
                if (one != other && one.Overlaps(other)) return new Finding.Refuted($"{one} and {other} overlap");
        foreach (var one in different)
            if (WhyNotOneRoot(p, one) is { } reason) return new Finding.Refuted(reason);
        foreach (var x in exact)
            foreach (var one in different)
                if (one.Contains(x)) return new Finding.Refuted($"{x} is in {one}, so a root is given twice");

        var (count, given) = (p.CountDifferentRealRoots(), different.Count + exact.Count);
        return given == count ? new Finding.Proved() : new Finding.Refuted($"there are {count} different real roots, and {given} are given");
    }

    private static string? WhyNotOneRoot(Polynomial p, Interval one)
    {
        if (one.From == one.To) return p.At(one.From).IsZero ? null : $"{one} is not a root";
        // Sturm's theorem needs ends that are not roots. The ends are not in the interval, so roots there may be divided out.
        var count = p.WithoutRoot(one.From).WithoutRoot(one.To).CountDifferentRealRoots(one.From, one.To);
        return count == 1 ? null : $"{one} holds {count} different roots";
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
