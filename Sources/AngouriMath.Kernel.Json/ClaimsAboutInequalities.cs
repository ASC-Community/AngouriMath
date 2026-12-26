//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json.Nodes;

namespace AngouriMath.Kernel.Json;

/// <summary>Claims about inequalities in x, for all x or with the set of all solutions.</summary>
internal static class ClaimsAboutInequalities
{
    private const int MostPieces = 101;

    public static string Check(JsonObject json)
    {
        if (json.ContainsKey("if")) throw new NotReadException("an inequality, or a claim with \"solution\", cannot have conditions for now: \"if\" is for claims with = and for antiderivatives, for all x");
        foreach (var (key, _) in json)
            if (key is not ("left" or "relation" or "right" or "solution" or "for_all")) throw new NotReadException($"'{key}' is not known: an inequality has \"left\", \"relation\" and \"right\", and \"for_all\" or \"solution\"");
        if (json.ContainsKey("solution") && json.ContainsKey("for_all")) throw new NotReadException("a claim has \"for_all\" or \"solution\", and not both");
        var list = json["solution"] as JsonArray;
        var work = new PolynomialQuotientArithmetic();
        var (left, relation, right) = (Side("left"), Claims.Text(json["relation"], "relation"), Side("right"));
        var signs = Claims.SignsFor(relation);
        var hasPoles = left.Q.Degree > 0 || right.Q.Degree > 0;
        if (!json.ContainsKey("solution"))
            return Claims.Answer(Inequality.HoldsForEveryX(left, right, signs), $"for every real x{(hasPoles ? " for which both sides have a value" : "")}: {left} {relation} {right}");
        if (list is null) throw new NotReadException("\"solution\" has to be a list of intervals and numbers, as in [\"(-infinity, 0)\", \"[1, sqrt(5))\", \"7\"]. It is [] if there is no solution");
        if (list.Count > MostPieces) throw new NotReadException($"a solution may have up to {MostPieces} intervals and numbers");
        var pieces = list.Select(piece => Piece(Claims.Text(piece, "a part of the solution"))).DistinctBy(Text).ToList();
        var claim = pieces.Count == 0 ? $"{left} {relation} {right} has no real solutions"
            : $"the real solutions of {left} {relation} {right} are exactly the numbers in: {string.Join("; ", pieces.Select(Text))}";
        if (pieces.Any(piece => piece.From is { Of: null } || piece.To is { Of: null })) claim += $". Here an interval as an end is the one x in it for which {((left - right).P.IsZero ? "one side has no value" : "the two sides are equal or one has no value")}";
        if (hasPoles) claim += ". An x for which one side has no value is no solution";
        return Claims.Answer(Inequality.HasSolutions(left, right, signs, pieces), claim);

        PolynomialQuotient Side(string side) => new Reader<PolynomialQuotient>(Claims.Text(json[side], side), work).Read();
    }

    // "(1, 2]", or "3" and "{3}" for one number.
    private static Piece Piece(string text)
    {
        var inside = text.Trim();
        if (inside is ['{', .., '}']) return Number(inside[1..^1]);
        if (Comma(inside) is not { } comma) return Number(inside);
        if (inside is not ['(' or '[', .., ')' or ']'] || Closed(inside) < inside.Length - 1) throw new NotReadException($"'{text}' is not an interval: write each interval by itself, as (a, b), [a, b), (a, b] or [a, b]");
        var (from, to) = (inside[1..comma].Trim(), inside[(comma + 1)..^1].Trim());
        var piece = new Piece(IsInfinity(from, '-') ? null : End(from), inside[0] == '[', IsInfinity(to, '+') ? null : End(to), inside[^1] == ']');
        return piece is { From: null, HasFrom: true } or { To: null, HasTo: true } ? throw new NotReadException($"'{text}' has infinity in it, which is no number: write ( and ) next to infinity") : piece;

        static Piece Number(string number)
        {
            var x = End(number);
            return new(x, true, x, true);
        }
    }

    // The first comma that is not in inner brackets.
    private static int? Comma(string text) => First(text, (c, depth) => c == ',' && depth <= 1);

    // Where the first bracket is closed.
    private static int? Closed(string text) => First(text, (c, depth) => c is ')' or ']' && depth == 0);

    private static int? First(string text, Func<char, int, bool> isIt)
    {
        var depth = 0;
        for (var k = 0; k < text.Length; k++)
        {
            depth += text[k] switch { '(' or '[' => 1, ')' or ']' => -1, _ => 0 };
            if (isIt(text[k], depth)) return k;
        }
        return null;
    }

    private static bool IsInfinity(string text, char sign)
        => (text.StartsWith(sign) ? text[1..].Trim() : sign == '+' ? text : "") is "infinity" or "inf" or "oo";

    private static End End(string text)
    {
        if (Claims.IsInterval(text))
            return Claims.IntervalOrNumber(text) is Interval place && (place.To - place.From).Sign > 0 ? new(null, place, $"{place}") : throw new NotReadException($"'{text}' has to have a first end below the second one");
        var x = Claims.Number(text);
        return x.IsReal ? Kernel.End.At(x) : throw new NotReadException($"'{text}' is not a real number");
    }

    private static string Text(Piece piece)
        => piece is { From: { } one, HasFrom: true, HasTo: true } && one == piece.To ? $"{{{one.Name}}}"
         : $"{(piece.HasFrom ? '[' : '(')}{piece.From?.Name ?? "-infinity"}, {piece.To?.Name ?? "infinity"}{(piece.HasTo ? ']' : ')')}";
}

/// <summary>Quotients of polynomials in x.</summary>
internal sealed class PolynomialQuotientArithmetic : IArithmetic<PolynomialQuotient>
{
    private const int HighestDegree = 100;
    // In microseconds, about.
    private readonly Work work = new(10_000_000);

    public PolynomialQuotient Number(Rational value) => new(new(value), new(1));
    public PolynomialQuotient Name(string name, PolynomialQuotient? argument)
        => name == "x" && argument is null ? new(new(0, 1), new(1)) : throw new NotReadException($"'{name}' is not known here: an inequality for all x, or one with a \"solution\", has the unknown x and fractions, with + - * / and whole powers");
    public PolynomialQuotient Add(PolynomialQuotient a, PolynomialQuotient b) => Allowed(a, b, (a, b) => a + b);
    public PolynomialQuotient Multiply(PolynomialQuotient a, PolynomialQuotient b) => Allowed(a, b, (a, b) => a * b);
    public PolynomialQuotient Divide(PolynomialQuotient a, PolynomialQuotient b)
        => b.P.IsZero ? throw new NotReadException("a division by 0") : Allowed(a, b, (a, b) => a / b);
    // For x = 0 some take 1 for x^0, and to others it has no value.
    public PolynomialQuotient? SpecialPower(PolynomialQuotient value, int power)
        => power > 0 ? null
         : value.P.IsZero ? throw new NotReadException("0^0 has no value")
         : value.P.Degree > 0 || value.Q.Degree > 0 ? throw new NotReadException("a power of 0 is not read for something with x: write 1")
         : Number(1);
    public long Size(PolynomialQuotient value) => value.P.Coefficients.Concat(value.Q.Coefficients).Max(Length.Of);

    private PolynomialQuotient Allowed(PolynomialQuotient a, PolynomialQuotient b, Func<PolynomialQuotient, PolynomialQuotient, PolynomialQuotient> of)
    {
        if (!work.Allows((double)Terms(a) * Terms(b), Size(a) + Size(b))) throw new NotReadException("reading this would take too long");
        var result = of(a, b);
        return Math.Max(result.Q.Degree, result.P.IsZero ? 0 : result.P.Degree) > HighestDegree ? throw new NotReadException($"the degree is above {HighestDegree}, with a common denominator") : result;

        static int Terms(PolynomialQuotient a) => a.P.Coefficients.Count + a.Q.Coefficients.Count;
    }
}
