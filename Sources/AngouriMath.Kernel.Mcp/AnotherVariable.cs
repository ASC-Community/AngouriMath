//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace AngouriMath.Kernel.Mcp;

/// <summary>Writes x for the variable of a claim, if it has another name: {"antiderivative": "t^2", "of": "2t", "for_all": ["t"]}.</summary>
/// <remarks>
/// An equality for all t is read by the kernel. For the other claims it has x only. This is done where the claim has one letter and no x, so that
/// it is not in doubt which one is meant. For ["t", "a"] it is, and the kernel declines that. An integral and a claim with "solution" have no list,
/// and there it is the letter of the functions. The answer is about x, and has a "note" that x stands for t.
/// </remarks>
internal static class AnotherVariable
{
    /// <summary>The verdict on the request, or on the one with x.</summary>
    public static string Check(string request, Func<string, string> check)
        => Rewritten(request) is var (letter, withX) ? Requests.WithNote(check(withX), $"In this answer x stands for {letter}") : check(request);

    private static (string Letter, string Request)? Rewritten(string request)
    {
        if (Requests.Read(request) is not { } json) return null;
        var list = json["for_all"] as JsonArray;
        if (json.ContainsKey("integral_of") || json.ContainsKey("solution") ? json.ContainsKey("for_all") : list is null || Requests.Text(json["relation"]) == "=") return null;
        // The others are numbers, as the ends of an integral, and the relation.
        var functions = json.Select(member => member.Key).Where(key => key is "antiderivative" or "of" or "integral_of" or "left" or "right" or "if").ToList();
        var texts = functions.SelectMany(key => Requests.Texts(json[key])).ToList();
        var numbers = json.Where(member => member.Key != "for_all" && !functions.Contains(member.Key)).SelectMany(member => Requests.Texts(member.Value));
        if (json.SelectMany(member => Requests.Texts(member.Value)).Any(Requests.HasX) || numbers.Any(number => Requests.Letters(number).Any())) return null;

        var used = texts.SelectMany(Requests.Letters).Distinct().ToList();
        var named = list is null ? used : [.. list.Select(name => Requests.Text(name) ?? "")];
        if (named is not [var letter] || !Requests.Letters(letter).SequenceEqual(named) || used.Any(other => other != letter)) return null;
        // With the letter a, asin(a) could be a*sin(a). The kernel says how it reads that, but only where it sees an a.
        if (letter == "a" && texts.Any(NameWithA.IsMatch)) return null;

        foreach (var key in functions)
            if (json[key] is JsonArray conditions) for (var k = 0; k < conditions.Count; k++) conditions[k] = WithX(conditions[k]);
            else json[key] = WithX(json[key]);
        if (list is not null) json["for_all"] = new JsonArray("x");
        return (letter, json.ToJsonString(Requests.Plain));

        JsonNode? WithX(JsonNode? node) => Requests.Text(node) is { } text ? Requests.Word.Replace(text, word => word.Value == letter ? "x" : word.Value) : node?.DeepClone();
    }

    private static readonly Regex NameWithA = new(@"\ba(sin|cos|tan|cot|sec|csc)");
}
