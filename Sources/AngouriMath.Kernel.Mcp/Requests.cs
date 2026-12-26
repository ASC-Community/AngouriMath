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

/// <summary>What the helps for language models need to look into a request, and to add to an answer.</summary>
internal static class Requests
{
    public static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>A name as the kernel finds it: all letters and digits that follow a letter. So 2t has the name t, and t2 is another one.</summary>
    public static readonly Regex Word = new("[A-Za-z][A-Za-z0-9]*");

    /// <summary>The request, or null if it is not a JSON object, or has a name twice. The kernel says what is wrong then.</summary>
    public static JsonObject? Read(string request)
    {
        try
        {
            return JsonNode.Parse(request, documentOptions: new() { AllowDuplicateProperties = false }) as JsonObject;
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException) { return null; }
    }

    /// <summary>The text, or null if it is none, or has half of a surrogate pair.</summary>
    public static string? Text(JsonNode? node)
    {
        try { return node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null; }
        catch (InvalidOperationException) { return null; }
    }

    /// <summary>The text, or those in the list.</summary>
    public static IEnumerable<string> Texts(JsonNode? node) => (node is JsonArray list ? list.Select(Text) : [Text(node)]).OfType<string>();

    /// <summary>The letters in it that can stand for numbers, in their order. These are all but e and i, which are numbers, x, and X, E and I.</summary>
    public static IEnumerable<string> Letters(string text) => Word.Matches(text).Select(word => word.Value).Where(word => word.Length == 1 && !"xieXIE".Contains(word[0])).Distinct();

    public static bool HasX(string text) => Word.Matches(text).Any(word => word.Value is "x" or "X");

    /// <summary>The answer with this before the note that it has.</summary>
    public static string WithNote(string answer, string note)
    {
        var json = JsonNode.Parse(answer)!;
        json["note"] = json["note"] is { } more ? $"{note}. {more}" : note;
        return json.ToJsonString(Plain);
    }
}
