//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;

namespace AngouriMath.Kernel;

/// <summary>Checks claims about every real x, and about every real x, a, b, ... at once.</summary>
/// <remarks>
/// With more letters than x the claim is about points: each gives x and each letter a number. All that is said here about one x is said about one point,
/// and nothing about points next to it. A term with a letter that is not named has no value at any point.
/// </remarks>
public static class ForEveryX
{
    // Small numbers come first, as the one that shows a claim to be false is part of the answer.
    private static readonly Rational[] Examples =
    [
        2, new(1, 2), -2, new(-1, 2), 3, -3, 1, -1, 0, new(3, 2), new(-3, 2), new(1, 3), new(-1, 3), 5, -5, new(5, 2), new(-5, 2), new(9, 2), new(-9, 2), new(1, 10), new(-1, 10),
        7, -7, 10, -10, 20, -20, new(101, 2), new(-101, 2), new(1, 100), new(-1, 100), 100, -100, 1000, -1000, new(1, 1000), new(-1, 1000), 1_000_000, -1_000_000
    ];

    // With more letters: each of these ten numbers for x, with each of the eight rows for the other letters. If there are more letters than numbers in a row, it begins again.
    // The first three rows have 5, 6 and 7 numbers, so that no two letters have equal numbers in each of them.
    // Square roots and logarithms need numbers above 0, and many claims that are false need one below 0. Rows with equal, large and small numbers are there too.
    private static readonly Rational[] ExamplesWithLetters = [2, new(1, 2), -2, new(-1, 2), 3, -3, new(1, 10), new(-1, 10), 1, 0];
    private static readonly Rational[][] Rows =
        [[2, 3, 5, 7, 11], [5, 3, 2, 1, new(1, 2), 4], [1, 5, 2, 3, new(1, 3), 6, 8], [1], [-1, 2, 1, 3, -2], [2, -1, 3, -2, 1], [-2, -3, -1, -5, -7], [new(1, 100), 100, -7, 1000, new(-1, 10)]];

    /// <summary>Whether left = right for every real x, and every real number for each of the letters, for which both sides have a value.</summary>
    /// <remarks>
    /// Refuted with one x: the enclosures show that both sides have a value there, and different ones. Proved if <see cref="Algebra"/> shows that left - right is 0 whenever it has a value.
    /// A claim about no x at all says nothing. So it is only proved if there is an example for which both sides have a value.
    /// The letters are the ones next to x that the sides can have, each of them an ASCII character, such as "ab".
    /// </remarks>
    public static Finding AreEqual(Term left, Term right, string letters = "") => AreEqual(left, right, 0, "the left side is", "the right side is", letters);

    /// <summary>Whether F' = f for every real x, and every real number for each of the letters, for which F, F' and f have a value. F' is the derivative of F by x, by the rules of <see cref="Derivative"/>.</summary>
    /// <remarks>The example is one more x to try.</remarks>
    public static Finding IsAntiderivative(Term F, Term f, Rational? example = null, string letters = "")
        => Derivative.Of(F) is { } derivative ? AreEqual(derivative, f, F, "F' is", "f is", letters, example) : new Finding.Unknown("it is nested too deeply");

    /// <summary>One of the examples for which f is shown to have a value and F is not, such as "x = -2" for F = ln(x) and f = 1/x. Null if there is none.</summary>
    /// <remarks>
    /// This proves nothing about F, and is no part of what <see cref="IsAntiderivative"/> says. F may have a value that is not shown: 1/tanh(e^x) has one for each x, and for x = -1000 it is too large.
    /// So only numbers from -10 to 10 are looked at, and F with more digits too.
    /// </remarks>
    public static string? ExampleWithoutF(Term F, Term f, string letters = "")
    {
        var names = Names(letters);
        return Points(names).Where(point => point.All(number => BigInteger.Abs(number.Numerator) <= 10 * number.Denominator))
            .FirstOrDefault(point => At(names, point, F, 64) is null && At(names, point, f, 64) is not null && At(names, point, F, 1024) is null) is { } found ? Text(names, found) : null;
    }

    private static char[] Names(string letters) => [.. letters.Prepend('x').Distinct()];

    private static IEnumerable<Rational[]> Points(char[] names)
        => names.Length == 1 ? Examples.Select(x => new[] { x })
         : ExamplesWithLetters.SelectMany(x => Rows.Select(row => names.Select((_, k) => k == 0 ? x : row[(k - 1) % row.Length]).ToArray()));

    private static Enclosure? At(char[] names, Rational[] point, Term term, int digits)
        => Enclosure.Of(term, digits, 0, new(point.Select((value, k) => KeyValuePair.Create(Term.Letter(names[k]), (Enclosure?)new Enclosure(value, value))), ReferenceEqualityComparer.Instance));

    private static string Text(char[] names, Rational[] point) => string.Join(", ", point.Select((value, k) => $"{names[k]} = {value}"));

    // The claim is about those x only for which this other term has a value too. So its parts, and those of a derivative, tell signs as well as those of the two sides.
    private static Finding AreEqual(Term left, Term right, Term other, string leftIs, string rightIs, string letters, Rational? example = null)
    {
        var difference = left - right;
        var names = Names(letters);
        var points = Points(names);
        if (example is { } given) points = points.Append([given]);
        var hasValue = new List<Rational[]>();
        foreach (var point in points)
            if (At(names, point, other, 64) is not null && At(names, point, difference, 64) is { } number)
                if (Refuted(number, point) is { } refuted) return refuted;
                else hasValue.Add(point);
        var none = names.Length == 1 ? "no x was found" : "no numbers for the letters were found";
        if (hasValue.Count == 0) return new Finding.Unknown($"{none} for which all of it has a value");
        // The first is for two sides without x.
        if (Decide.SignOf(difference) == Sign.Zero || Algebra.ShowsZero(difference, other)) return new Finding.Proved();
        // For a difference as small as 10^-300, which takes longer.
        foreach (var point in hasValue.Take(10))
            if (At(names, point, difference, 1024) is { } number && Refuted(number, point) is { } refuted) return refuted;
        return new Finding.Unknown($"{none} for which they differ, and it is not proved that there is none");

        Finding? Refuted(Enclosure number, Rational[] point)
        {
            var at = Text(names, point);
            return number.Low.Sign > 0 ? new Finding.Refuted($"for {at} {leftIs} larger")
                 : number.High.Sign < 0 ? new Finding.Refuted($"for {at} {rightIs} larger")
                 : null;
        }
    }
}
