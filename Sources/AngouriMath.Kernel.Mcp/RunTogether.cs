//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace AngouriMath.Kernel.Mcp;

/// <summary>Takes arguments apart that a model has run together: {"antiderivative": "ln(x)&lt;/antiderivative>\n&lt;parameter name=\"of\">1/x", "for_all": ["x"]}.</summary>
/// <remarks>
/// Of 2,305 requests of a small model 183 were like this, and 178 of them have the form that is read here. Nothing is guessed: the whole text has
/// this form, each name in it is one that a tool has, and none is there already. Any other request goes to the kernel as it is, which declines it
/// for its "&lt;/". The answer has a "note" with what was split off, as not every argument is a part of the claim.
/// </remarks>
internal static class RunTogether
{
    // The last argument may lack its end. No formula has < or > in it. (?>\s*) is only so that a text with many spaces takes no longer.
    private static readonly Regex Form = new("""
        \A (?<text>[^<>]*) </(?<name>\w+)>
        (?: (?>\s*) (?: <parameter[ ]name="(?<name>\w+)"> (?<text>[^<>]*) (?: </parameter> | \z )
                      | <(?<name>\w+)> (?<text>[^<>]*) (?: </\k<name>> | \z ) ) )+
        (?>\s*) (?: </invoke> (?>\s*) )? \z
        """, RegexOptions.IgnorePatternWhitespace | RegexOptions.ExplicitCapture);

    /// <summary>The verdict on the request, or on the one with its arguments taken apart.</summary>
    public static string Check(string request, Func<string, string> check)
    {
        if (!request.Contains("</") || Apart(request) is not var (apart, note)) return check(request);
        var answer = JsonNode.Parse(check(apart))!.AsObject();
        answer["note"] = note;
        return answer.ToJsonString(Plain);
    }

    private static (string Request, string Note)? Apart(string request)
    {
        JsonObject json;
        List<(string Name, string Text)> joined;
        try
        {
            if (JsonNode.Parse(request, documentOptions: new() { AllowDuplicateProperties = false }) is not JsonObject given) return null;
            json = given;
            joined = [.. json.Where(member => member.Value is JsonValue value && value.TryGetValue<string>(out var text) && text.Contains("</")).Select(member => (member.Key, (string)member.Value!))];
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException) { return null; }
        if (joined is not [var (first, all)] || Form.Match(all) is not { Success: true } match) return null;

        var (names, texts) = (match.Groups["name"].Captures, match.Groups["text"].Captures);
        if (names[0].Value != first && names[0].Value != "parameter") return null;
        var others = names.Skip(1).Zip(texts.Skip(1), (name, text) => (Name: name.Value, Value: Value(name.Value, text.Value.Trim()))).ToList();
        var every = json.Select(member => member.Key).Concat(others.Select(other => other.Name)).ToList();
        if (every.Distinct().Count() < every.Count || !Tools.OneHas(every)) return null;

        json[first] = texts[0].Value;
        foreach (var (name, value) in others) json[name] = value;
        var note = $"\"{first}\" held more than one argument. This was split off: {string.Join(", ", others.Select(other => $"\"{other.Name}\": {other.Value.ToJsonString(Plain)}"))}. Send each argument by itself";
        return (json.ToJsonString(Plain), note);
    }

    /// <summary>The text, or the list that it is, where a list is asked for: ["x", "a"].</summary>
    private static JsonNode Value(string name, string text)
    {
        if (Tools.IsList(name) && text.StartsWith('['))
            try { return JsonNode.Parse(text)!; }
            catch (JsonException) { }
        return JsonValue.Create(text);
    }

    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
}
