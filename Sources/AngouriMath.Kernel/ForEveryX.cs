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
/// With conditions the claim is about the points where all of them hold, see <see cref="TermCondition"/>. So one more term has to have a value there.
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
    public static Finding AreEqual(Term left, Term right, string letters = "", params TermCondition[] conditions) => AreEqual(left, right, 0, "the left side is", "the right side is", letters, conditions);

    /// <summary>Whether F' = f for every real x, and every real number for each of the letters, for which F, F' and f have a value. F' is the derivative of F by x, by the rules of <see cref="Derivative"/>.</summary>
    /// <remarks>The example is one more x to try. It is of no use with other letters, as they have no numbers there.</remarks>
    public static Finding IsAntiderivative(Term F, Term f, Rational? example = null, string letters = "", params TermCondition[] conditions)
        => Derivative.Of(F) is { } derivative ? AreEqual(derivative, f, F, "F' is", "f is", letters, conditions, example) : new Finding.Unknown("it is nested too deeply");

    /// <summary>One of the examples for which f has a value and F has none, such as "x = -2" for F = ln(x) and f = 1/x. Null if this is shown for none of them.</summary>
    /// <remarks>
    /// It is no part of what <see cref="IsAntiderivative"/> says. Null does not mean that F has a value wherever f has one: only the examples are looked at.
    /// F can also have a value that is not shown, as it is too large, or as a number under a root is 0 and only seems to be near 0. Such an example is not named.
    /// </remarks>
    public static string? ExampleWithoutF(Term F, Term f, string letters = "", params TermCondition[] conditions)
    {
        var names = Names(letters, conditions);
        var where = f + TermCondition.AllHold(conditions);
        return Points(names, conditions).FirstOrDefault(point => At(names, point, F, 64) is null && At(names, point, where, 64) is not null
            && (HasNoValue(names, point, F, 64) || HasNoValue(names, point, F, 1024))) is { } found ? Text(names, found) : null;
    }

    // A term has a value only if each of its parts has one. So one part is enough that is a division by 0, a root of a number below 0, or a logarithm of one that is not above 0.
    private static bool HasNoValue(char[] names, Rational[] point, Term term, int bits)
    {
        var known = Known(names, point);
        var (parts, seen) = (new Stack<Term>([term]), new HashSet<Term>(ReferenceEqualityComparer.Instance));
        while (parts.TryPop(out var part))
        {
            if (!seen.Add(part)) continue;
            switch (part)
            {
                case Term.Sum(var a, var b): parts.Push(a); parts.Push(b); break;
                case Term.Product(var a, var b): parts.Push(a); parts.Push(b); break;
                case Term.Quotient(var a, var b):
                    if (Of(b) is { Low.IsZero: true, High.IsZero: true }) return true;
                    parts.Push(a); parts.Push(b);
                    break;
                case Term.SquareRoot(var a):
                    if (Of(a)?.High.Sign < 0) return true;
                    parts.Push(a);
                    break;
                case Term.Logarithm(var a):
                    if (Of(a)?.High.Sign <= 0) return true;
                    parts.Push(a);
                    break;
                case Term.Exponential(var a): parts.Push(a); break;
                case Term.Sine(var a): parts.Push(a); break;
                case Term.Cosine(var a): parts.Push(a); break;
                case Term.Arctangent(var a): parts.Push(a); break;
            }
        }
        return false;

        Enclosure? Of(Term a) => Enclosure.Of(a, bits, 0, known);
    }

    // A letter that is equal to a term gets no number of its own.
    internal static char[] Names(string letters, TermCondition[] conditions) => [.. letters.Prepend('x').Distinct().Where(name => !conditions.Any(condition => condition.Relation == "=" && condition.Left == Term.Letter(name)))];

    // Conditions such as 2 < x and x < 3 need other numbers. Nothing depends on them, as each condition is checked at each point.
    private static IEnumerable<Rational[]> Points(char[] names, TermCondition[] conditions)
    {
        if (conditions.Length == 0) return Points(names);
        var ends = names.Select(name => Ends(name, conditions)).ToArray();
        return Points(names).Select(point => point.Select((value, k) => Between(value, ends[k].Low, ends[k].High)).ToArray());
    }

    // The largest number that the letter has to be above, and the smallest that it has to be below, or numbers close to these.
    private static (Rational? Low, Rational? High) Ends(char name, TermCondition[] conditions)
    {
        var (low, high) = ((Rational?)null, (Rational?)null);
        foreach (var condition in conditions)
        {
            if (condition.Relation is not (['<', ..] or ['>', ..])) continue;
            var (less, more) = condition.Relation[0] == '<' ? (condition.Left, condition.Right) : (condition.Right, condition.Left);
            if (more == Term.Letter(name) && Enclosure.Of(less, 16)?.High is { } a && !((a - low)?.Sign <= 0)) low = a;
            if (less == Term.Letter(name) && Enclosure.Of(more, 16)?.Low is { } b && !((b - high)?.Sign >= 0)) high = b;
        }
        return (low, high);
    }

    // The value, if it is from low to high. If not, one that is between them.
    private static Rational Between(Rational value, Rational? low, Rational? high)
    {
        if (!((value - low)?.Sign < 0 || (high - value)?.Sign < 0)) return value;
        var size = new Rational(2, 3) * value.Sign * value;
        return (low, high) switch
        {
            ({ } a, { } b) => a + (b - a) / (2 + size),
            ({ } a, null) => a + size,
            (_, { } b) => b - size,
            _ => value
        };
    }

    private static IEnumerable<Rational[]> Points(char[] names)
        => names.Length == 1 ? Examples.Select(x => new[] { x })
         : ExamplesWithLetters.SelectMany(x => Rows.Select(row => names.Select((_, k) => k == 0 ? x : row[(k - 1) % row.Length]).ToArray()));

    private static Enclosure? At(char[] names, Rational[] point, Term term, int bits) => Enclosure.Of(term, bits, 0, Known(names, point));

    private static Dictionary<Term, Enclosure?> Known(char[] names, Rational[] point)
        => new(point.Select((value, k) => KeyValuePair.Create(Term.Letter(names[k]), (Enclosure?)new Enclosure(value, value))), ReferenceEqualityComparer.Instance);

    private static string Text(char[] names, Rational[] point) => string.Join(", ", point.Select((value, k) => $"{names[k]} = {value}"));

    // The claim is about those x only for which this other term has a value too. For 0 that is each x.
    // Its parts, and those of a derivative, tell signs as well as those of the two sides.
    internal static Finding AreEqual(Term left, Term right, Term other, string leftIs, string rightIs, string letters, TermCondition[] conditions, Rational? example = null, bool withX = true)
    {
        var difference = left - right;
        var names = Names(letters, conditions);
        // For two sides without x, it is not among the numbers of an example. If there is no other letter, it has a number, and nothing is said about that.
        if (!withX && names.Length > 1) names = names[1..];
        var points = Points(names, conditions);
        var where = TermCondition.AllHold(conditions);
        if (conditions.Length > 0) other += where;
        if (example is { } given) points = points.Append([given]);
        var hasValue = new List<Rational[]>();
        foreach (var point in points)
            if (At(names, point, other, 64) is not null && At(names, point, difference, 64) is { } number)
                if (Refuted(number, point) is { } refuted) return refuted;
                else hasValue.Add(point);
        var none = withX && names is ['x'] ? "no x was found" : "no numbers for the letters were found";
        if (hasValue.Count == 0) return new Finding.Unknown(conditions.Length == 0 ? $"{none} for which all of it has a value"
            : points.Any(point => At(names, point, where, 64) is not null) ? $"{none} for which the conditions hold and all of it has a value"
            : $"{none} for which the conditions hold, so the claim may be about nothing");
        // The first is for two sides without x.
        if (Decide.SignOf(difference) == Sign.Zero || Algebra.ShowsZero(difference, other)) return new Finding.Proved();
        // For a difference as small as 10^-300, which takes longer.
        foreach (var point in hasValue.Take(10))
            if (At(names, point, difference, 1024) is { } number && Refuted(number, point) is { } refuted) return refuted;
        return new Finding.Unknown($"{none} for which they differ, and it is not proved that there is none");

        Finding? Refuted(Enclosure number, Rational[] point)
        {
            var at = withX || names is not ['x'] ? $"for {Text(names, point)} " : "";
            return number.Low.Sign > 0 ? new Finding.Refuted($"{at}{leftIs} larger")
                 : number.High.Sign < 0 ? new Finding.Refuted($"{at}{rightIs} larger")
                 : null;
        }
    }
}
