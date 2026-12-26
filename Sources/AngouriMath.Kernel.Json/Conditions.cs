//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace AngouriMath.Kernel.Json;

/// <summary>Conditions in a claim for every x, as in "if": ["a > 0", "x != 1", "c = 0"].</summary>
internal static class Conditions
{
    private const int Most = 10;

    /// <summary>The conditions. After this, the arithmetic reads the value in the place of each letter that they give one.</summary>
    /// <remarks>So the claim is written with these values, and the derivative is that of F with them. No value has a letter in it that is given one too, so the order does not matter.</remarks>
    public static TermCondition[] Read(JsonNode? list, TermArithmetic arithmetic, string letters, bool isAntiderivative)
    {
        var texts = (list as JsonArray ?? throw new NotReadException("\"if\" has to be a list")).Select(one => Claims.Text(one, "a condition")).ToList();
        if (texts.Count > Most) throw new NotReadException($"there may be up to {Most} conditions");
        var all = texts.Select(Parts).ToList();
        foreach (var (letter, relation, _) in all)
            if (relation == "=" && !arithmetic.Given.TryAdd(letter, null)) throw new NotReadException($"'{letter}' is given a value twice");
        if (isAntiderivative) arithmetic.Given["x"] = null;
        var values = all.Where(one => one.Relation == "=").Select(one => (one.Left, Value: Side(one.Right))).ToList();
        arithmetic.Given.Remove("x");
        foreach (var (letter, value) in values) arithmetic.Given[letter] = value;
        return [.. all.Select(one => new TermCondition(one.Relation == "=" ? Term.Letter(one.Left[0]) : Side(one.Left).Term, one.Relation, Side(one.Right).Term))];

        CountedTerm Side(string text) => new Reader<CountedTerm>(text, arithmetic).Read();

        // Of an equation the letter comes first.
        (string Left, string Relation, string Right) Parts(string text)
        {
            if (Regex.Split(text, "(!=|<=|>=|<|>|=)") is not [var left, var relation, var right]) throw new NotReadException($"'{text}' is not a condition: write one such as a > 0, a >= 0, a != 0 or a = 0, and 0 < a < 1 as two");
            if (relation != "=") return (left, relation, right);
            (left, right) = (left.Trim(), right.Trim());
            return IsLetter(left) ? (left, relation, right) : IsLetter(right) ? (right, relation, left)
                 : throw new NotReadException($"'{text}' is not read: a condition with = gives a value to one of the letters in \"for_all\" other than x, such as c = 0 or c = a^2");
        }

        bool IsLetter(string text) => text.Length == 1 && letters.Contains(text);
    }

    /// <summary>Such as " with a > 0 and c = 0", for the claim. The note says what is easily misread.</summary>
    public static string Text(TermCondition[] conditions, ref string note)
    {
        if (conditions.Length == 0) return "";
        var text = string.Join(" and ", conditions.Select(condition => $"{condition}").Distinct());
        // Is ln(x) != 0 true for x = -1? Here it is not.
        if (conditions.Any(condition => Letters(condition.Left).CanHaveNoValue || Letters(condition.Right).CanHaveNoValue)) note += ". A condition holds only where both of its sides have a value";
        return $" with {text}";
    }

    // Whether the term has a letter in it, and whether it can be without a value for some numbers. This only decides about the note, so it may be too careful: x^2 + 1 is not seen to be other than 0.
    private static (bool Any, bool CanHaveNoValue) Letters(Term term)
    {
        switch (term)
        {
            case Term.Variable: return (true, false);
            case Term.Sum(var a, var b): return Either(Letters(a), Letters(b));
            case Term.Product(var a, var b): return Either(Letters(a), Letters(b));
            case Term.Quotient(var a, var b): return Either(Letters(a), OnlyForSome(Letters(b)));
            // As abs(a) is written.
            case Term.SquareRoot(Term.Product(var a, var b)) when a == b: return Letters(a);
            case Term.SquareRoot(var a): return OnlyForSome(Letters(a));
            case Term.Logarithm(var a): return OnlyForSome(Letters(a));
            case Term.Exponential(var a): return Letters(a);
            case Term.Sine(var a): return Letters(a);
            case Term.Cosine(var a): return Letters(a);
            case Term.Arctangent(var a): return Letters(a);
            default: return default;
        }

        static (bool, bool) OnlyForSome((bool Any, bool) a) => (a.Any, a.Any);
        static (bool, bool) Either((bool, bool) a, (bool, bool) b) => (a.Item1 || b.Item1, a.Item2 || b.Item2);
    }
}
