//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace AngouriMath.Kernel.Mcp;

/// <summary>Writes x for the variable of a claim about an antiderivative or an integral, if it has another name: {"antiderivative": "t^2", "of": "2t", "for_all": ["t"]}.</summary>
/// <remarks>
/// The kernel has x for this only. It is done where the claim has one letter only and no x, so that it is not in doubt which one is meant. For ["t", "a"] it
/// is, and the kernel declines that. An integral has no list, and there it is the letter of the function.
/// The answer is about x, and has a "note" that x stands for t.
/// </remarks>
internal static class AnotherVariable
{
    /// <summary>The verdict on the request, or on the one with x.</summary>
    public static string Check(string request, Func<string, string> check)
        => WithX(request) is var (letter, withX) ? Requests.WithNote(check(withX), $"In this answer x stands for {letter}") : check(request);

    private static (string Letter, string Request)? WithX(string request)
    {
        if (Requests.Read(request) is not { } json) return null;
        var isIntegral = json.ContainsKey("integral_of") && !json.ContainsKey("for_all");
        if (!isIntegral && !(json.Count == 3 && json.ContainsKey("antiderivative") && json.ContainsKey("of") && json["for_all"] is JsonArray)) return null;
        var functions = new[] { "antiderivative", "of", "integral_of" }.Where(json.ContainsKey).ToList();
        var texts = functions.ConvertAll(key => Requests.Text(json[key]) ?? "");
        // The ends, the value and the pole of an integral are numbers.
        var numbers = json.Where(member => isIntegral && !functions.Contains(member.Key)).Select(member => Requests.Text(member.Value) ?? "").ToList();
        if (texts.Concat(numbers).Any(Requests.HasX) || numbers.Any(number => Requests.Letters(number).Any())) return null;

        var named = isIntegral ? Requests.Letters(Requests.Text(json["integral_of"]) ?? "").ToList() : [.. json["for_all"]!.AsArray().Select(name => Requests.Text(name) ?? "")];
        if (named is not [var letter] || !Requests.Letters(letter).SequenceEqual(named) || texts.SelectMany(Requests.Letters).Any(other => other != letter)) return null;
        // With the letter a, asin(a) could be a*sin(a). The kernel says how it reads that, but only where it sees an a.
        if (letter == "a" && texts.Any(NameWithA.IsMatch)) return null;

        foreach (var (key, text) in functions.Zip(texts)) json[key] = Requests.Word.Replace(text, word => word.Value == letter ? "x" : word.Value);
        if (!isIntegral) json["for_all"] = new JsonArray("x");
        return (letter, json.ToJsonString(Requests.Plain));
    }

    private static readonly Regex NameWithA = new(@"\ba(sin|cos|tan|cot|sec|csc)");
}
