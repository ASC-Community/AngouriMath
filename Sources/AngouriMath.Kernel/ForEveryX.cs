//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Kernel;

/// <summary>Checks claims about every real x.</summary>
public static class ForEveryX
{
    // Small numbers come first, as the one that shows a claim to be false is part of the answer.
    private static readonly Rational[] Examples =
    [
        2, new(1, 2), -2, new(-1, 2), 3, -3, 1, -1, 0, new(3, 2), new(-3, 2), new(1, 3), new(-1, 3), 5, -5, new(5, 2), new(-5, 2), new(9, 2), new(-9, 2), new(1, 10), new(-1, 10),
        7, -7, 10, -10, 20, -20, new(101, 2), new(-101, 2), new(1, 100), new(-1, 100), 100, -100, 1000, -1000, new(1, 1000), new(-1, 1000), 1_000_000, -1_000_000
    ];

    /// <summary>Whether left = right for every real x for which both sides have a value.</summary>
    /// <remarks>
    /// Refuted with one x: the enclosures show that both sides have a value there, and different ones. Proved if <see cref="Algebra"/> shows that left - right is 0 whenever it has a value.
    /// A claim about no x at all says nothing. So it is only proved if there is an example for which both sides have a value.
    /// </remarks>
    public static Finding AreEqual(Term left, Term right) => AreEqual(left, right, 0, "the left side is", "the right side is");

    /// <summary>Whether F' = f for every real x for which F, F' and f have a value. F' is the derivative of F by the rules of <see cref="Derivative"/>.</summary>
    /// <remarks>The example is one more x to try.</remarks>
    public static Finding IsAntiderivative(Term F, Term f, Rational? example = null)
        => Derivative.Of(F) is { } derivative ? AreEqual(derivative, f, F, "F' is", "f is", example) : new Finding.Unknown("it is nested too deeply");

    // The claim is about those x only for which this other term has a value too. So its parts, and those of a derivative, tell signs as well as those of the two sides.
    private static Finding AreEqual(Term left, Term right, Term other, string leftIs, string rightIs, Rational? example = null)
    {
        var difference = left - right;
        var hasValue = new List<Rational>();
        foreach (var x in example is { } given ? [.. Examples, given] : Examples)
            if (Enclosure.Of(other, 64, x) is not null && Enclosure.Of(difference, 64, x) is { } number)
                if (Refuted(number, x) is { } refuted) return refuted;
                else hasValue.Add(x);
        if (hasValue.Count == 0) return new Finding.Unknown("no x was found for which all of it has a value");
        // The first is for two sides without x.
        if (Decide.SignOf(difference) == Sign.Zero || Algebra.ShowsZero(difference, other)) return new Finding.Proved();
        // For a difference as small as 10^-300, which takes longer.
        foreach (var x in hasValue.Take(10))
            if (Enclosure.Of(difference, 1024, x) is { } number && Refuted(number, x) is { } refuted) return refuted;
        return new Finding.Unknown("no x was found for which they differ, and it is not proved that there is none");

        Finding? Refuted(Enclosure number, Rational x)
            => number.Low.Sign > 0 ? new Finding.Refuted($"for x = {x} {leftIs} larger")
             : number.High.Sign < 0 ? new Finding.Refuted($"for x = {x} {rightIs} larger")
             : null;
    }
}
