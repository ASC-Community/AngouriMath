//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace AngouriMath.Kernel.Mcp;

/// <summary>Says more about why a request is declined: which bracket has no partner, how infinity is written and that there is no integral, and all the letters that are missing in "for_all".</summary>
/// <remarks>The verdict stays "declined". The kernel stops at the first thing that it cannot read, and then repeats the whole text, which can be 2,000 characters.</remarks>
internal static class Reasons
{
    private const int MostShown = 40;

    /// <summary>The verdict on the request.</summary>
    public static string Check(string request, Func<string, string> check)
    {
        var text = check(request);
        if (CommandLine.Status(text) != "declined" || Requests.Read(request) is not { } json) return text;
        var answer = JsonNode.Parse(text)!;
        if ((Bracket(json, (string)answer["reason"]!) ?? Infinity(json, (string)answer["reason"]!, check) ?? Letters(json, check)) is not { } reason) return text;
        answer["reason"] = reason;
        return answer.ToJsonString(Requests.Plain);
    }

    private static string? Bracket(JsonObject json, string reason)
    {
        foreach (var (key, value) in json)
            foreach (var text in Requests.Texts(value))
            {
                var endsEarly = reason == $"'{text}' ends too early";
                if (!endsEarly && !(reason.StartsWith("')' was not expected at position ") && reason.EndsWith($" of '{text}'"))) continue;
                var open = new Stack<int>();
                for (var at = 0; at < text.Length; at++)
                    if (text[at] == '(') open.Push(at);
                    // The kernel reads from the left too. If it stopped here, nothing else is wrong before.
                    else if (text[at] == ')' && !open.TryPop(out _))
                        return reason.Contains($" at position {at + 1} of ") ? $"\"{key}\" has a ')' at position {at + 1} that no '(' belongs to: '{Until(text, at)}'" : null;
                return endsEarly && open.Count > 0 ? $"\"{key}\" lacks {(open.Count == 1 ? "a ')'" : $"{open.Count} ')'")}: the '(' at position {open.Peek() + 1} is not closed: '{From(text, open.Peek())}'" : null;
            }
        return null;
    }

    private static readonly Regex Infinite = new(@"inf|∞|(?<![a-z])oo(?![a-z])", RegexOptions.IgnoreCase);
    private static readonly Regex NoValue = new("diverg|undefined|not |n't |none|no integral|^(DNE|NaN)$", RegexOptions.IgnoreCase);

    /// <summary>How infinity is written in a claim about an integral, and where, and how to claim that there is none. The kernel only says that it does not know the word.</summary>
    private static string? Infinity(JsonObject json, string reason, Func<string, string> check)
    {
        foreach (var key in new[] { "from", "to", "is", "pole" })
        {
            if (Requests.Text(json[key]) is not { } text || !Infinite.IsMatch(text) && !(key == "is" && NoValue.IsMatch(text))) continue;
            var withNumber = (JsonObject)json.DeepClone();
            withNumber[key] = "1";
            // If a number does not help, the reason is about something else.
            if ((string?)JsonNode.Parse(check(withNumber.ToJsonString()))!["reason"] == reason) continue;
            return key is "from" or "to" ? $"\"{key}\" is '{Until(text, text.Length - 1)}': write \"infinity\" or \"-infinity\", with nothing next to it"
                : key == "is" ? "\"is\" has to be a number, or \"none\": that claims that there is no integral, and does not say whether it is infinite"
                : "\"pole\" has to be a number. An infinite end is tried without it";
        }
        return null;
    }

    /// <summary>All letters that the claim has and its list lacks. The kernel only names the first.</summary>
    private static string? Letters(JsonObject json, Func<string, string> check)
    {
        if (json["for_all"] is not JsonArray list) return null;
        List<string> given = [.. Requests.Texts(list)];
        List<string> missing = [.. json.SelectMany(member => Requests.Texts(member.Value)).SelectMany(Requests.Letters).Distinct().Except(given)];
        if (missing.Count == 0) return null;
        var before = (JsonArray)list.DeepClone();
        foreach (var letter in missing) list.Add(letter);
        // If something else is wrong too, such as d/dx or "with T = ...", the kernel's reason is better.
        if (CommandLine.Status(check(json.ToJsonString())) is var status && status == "declined") return null;
        return $"\"for_all\" is {before.ToJsonString(Requests.Plain)} and lacks {string.Join(", ", missing)}. If {(missing.Count == 1 ? "this is a letter" : "these are letters")} of the problem, write "
            + $"\"for_all\": {list.ToJsonString(Requests.Plain)}{(status == "proved" ? ": that is proved" : "")}. If one is short for something, write that instead";
    }

    private static string From(string text, int at) => text.Length - at <= MostShown ? text[at..] : text[at..(at + MostShown)] + "...";
    private static string Until(string text, int at) => at < MostShown ? text[..(at + 1)] : "..." + text[(at + 1 - MostShown)..(at + 1)];
}
