//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json;
using System.Text.Json.Nodes;

namespace AngouriMath.Kernel.Json;

/// <summary>Claims in, verdicts out, both as JSON.</summary>
/// <remarks>
/// A request is {"polynomial": "x^3 - 2", "over": "real", "roots": ["(1, 2)"]}, and claims that these are all the roots.
/// The answer has a "status": "proved", "refuted" with a "reason", or "declined" with a "reason" where the request cannot be read.
/// "claim" says in full what was checked, from what was read and not from the request, so that a misreading is visible.
/// </remarks>
public static class Claims
{
    /// <summary>The verdict on one request.</summary>
    public static string Check(string request)
    {
        try
        {
            var json = JsonNode.Parse(request, documentOptions: new() { AllowDuplicateProperties = false }) as JsonObject ?? throw new NotReadException("the request has to be a JSON object");
            foreach (var (key, _) in json)
                if (key is not ("polynomial" or "over" or "roots")) throw new NotReadException($"'{key}' is not known: a request has \"polynomial\", \"over\" and \"roots\"");
            var p = new Reader<Polynomial>(Text(json["polynomial"], "polynomial"), new PolynomialArithmetic()).Read();
            var roots = (json["roots"] as JsonArray ?? throw new NotReadException("\"roots\" has to be a list")).Select(root => Text(root, "a root")).ToList();
            return Text(json["over"], "over") switch
            {
                "complex" when roots.Any(IsInterval) => throw new NotReadException("an interval holds real roots only: use it with \"over\": \"real\""),
                "complex" => All(p, "complex", roots.Select(Number), RootSet.Check),
                "real" when roots.Any(IsInterval) => All(p, "real", roots.Select(IntervalOrFraction), RootSet.CheckRealIntervals),
                "real" => All(p, "real", roots.Select(Number), RootSet.CheckReal),
                _ => throw new NotReadException("\"over\" has to be \"real\" or \"complex\"")
            };
        }
        catch (JsonException) { return Answer("declined", "the request is not valid JSON, or has a name twice", null); }
        catch (NotReadException notRead) { return Answer("declined", notRead.Message, null); }
    }

    private static string All<T>(Polynomial p, string kind, IEnumerable<T> roots, Func<Polynomial, IEnumerable<T>, Finding> check)
    {
        var all = roots.ToList();
        var claim = all.Count == 0 ? $"{p} = 0 has no {kind} roots" : $"the {kind} roots of {p} = 0 are exactly: {string.Join("; ", all.Select(root => root is Interval { From: var a, To: var b } && a != b ? $"one in {root}" : $"{root}"))}";
        return check(p, all) switch
        {
            Finding.Refuted(var reason) => Answer("refuted", reason, claim),
            _ => Answer("proved", null, claim)
        };
    }

    private static string Text(JsonNode? node, string what) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : throw new NotReadException($"{what} has to be a text");

    private static QuadraticNumber Number(string root) => new Reader<Surd>(root, new SurdArithmetic()).Read().Number;

    private static bool IsInterval(string root) => root.Contains(',');

    private static Interval IntervalOrFraction(string root)
    {
        if (!IsInterval(root)) return new(Fraction(root), Fraction(root));
        var inside = root.Trim();
        return inside.StartsWith('(') && inside.EndsWith(')') && inside[1..^1].Split(',') is [var from, var to]
            ? new(Fraction(from), Fraction(to))
            : throw new NotReadException($"'{root}' is not an interval: write (a, b)");
    }

    private static Rational Fraction(string text)
        => Number(text) is { Radicand.IsZero: true, Center: var value } ? value : throw new NotReadException($"'{text}' is not a fraction: next to an interval, give each root as a fraction or an interval");

    private static string Answer(string status, string? reason, string? claim)
    {
        var answer = new JsonObject { ["status"] = status };
        if (reason is not null) answer["reason"] = reason;
        if (claim is not null) answer["claim"] = claim;
        return answer.ToJsonString(new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }
}
