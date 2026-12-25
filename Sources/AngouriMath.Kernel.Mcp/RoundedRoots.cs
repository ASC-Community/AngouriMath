//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace AngouriMath.Kernel.Mcp;

/// <summary>Says what to write for a rounded root: 1.2599 is not a root of x^3 - 2, and that is refuted, but there is one in (1.2598, 1.2600).</summary>
/// <remarks>
/// The verdict stays as it is, and only its reason gets longer. What is proposed is asked of the kernel first. If it is proved, the reason says so,
/// and otherwise it says why not. So nothing here has to be right for the answer to be true.
/// </remarks>
internal static class RoundedRoots
{
    private static readonly Regex Decimal = new(@"\A *(?<minus>-?) *(?<whole>[0-9]{1,50})\.(?<part>[0-9]{1,50}) *\z", RegexOptions.ExplicitCapture);

    /// <summary>The verdict on the request. Where it is refuted as a decimal is not a root, the reason has an interval for it.</summary>
    public static string Check(string request, Func<string, string> check)
    {
        var text = check(request);
        if (CommandLine.Status(text) != "refuted" || !request.Contains("\"roots\"")) return text;
        var (answer, json) = (JsonNode.Parse(text)!, JsonNode.Parse(request)!);
        if ((string?)json["over"] != "real" || json["factors"] is not null || json["roots"] is not JsonArray list) return text;
        var (roots, reason) = (list.Select(root => (string)root!).ToList(), (string)answer["reason"]!);

        // The kernel names the first one that is not a root. Those before it are roots, and the decimals after it may be rounded too.
        var first = roots.FindIndex(root => Interval(root) is var (value, _) && reason == $"{value} is not a root");
        if (first < 0) return text;
        var instead = roots.Select((root, at) => at >= first && Interval(root) is var (_, interval) ? interval : root).ToList();
        json["roots"] = new JsonArray([.. instead.Select(root => JsonValue.Create(root))]);
        var (status, why) = JsonNode.Parse(check(json.ToJsonString()))! is var next ? ((string)next["status"]!, (string?)next["reason"]) : default;
        var proposed = $"\"roots\": {json["roots"]!.ToJsonString(Plain)}";
        answer["reason"] = $"{reason}. If it is rounded, write an interval for it" + status switch
        {
            "proved" => $". This is proved: {proposed}",
            "refuted" => $". But {proposed} is refuted too: {why}",
            // The kernel does not read a root with a square root next to an interval.
            _ => $", such as {instead[first]}, and also for each root with a square root"
        };
        return answer.ToJsonString(Plain);
    }

    /// <summary>The value of a decimal such as 0.1086311631 and an interval around it, here (0.1086, 0.1087). Null for all others.</summary>
    /// <remarks>
    /// A number that is rounded or cut off to this decimal is less than one unit of its last place away, and so it is in the interval. The ends are
    /// rounded outwards to four places, or to four digits that are not 0, as this is easier to write.
    /// </remarks>
    private static (Rational Value, string Text)? Interval(string root)
    {
        if (Decimal.Match(root) is not { Success: true } match) return null;
        var (whole, part) = (match.Groups["whole"].Value, match.Groups["part"].Value);
        var (isNegative, digits) = (match.Groups["minus"].Length > 0, BigInteger.Parse(whole + part));
        if (digits.IsZero) return null;
        var places = Math.Min(part.Length, 4 + (whole.Trim('0') == "" ? part.Length - part.TrimStart('0').Length : 0));
        var unit = BigInteger.Pow(10, part.Length - places);
        var (nearer, farther) = ((digits - 1) / unit, digits / unit + 1);
        return (new(isNegative ? -digits : digits, BigInteger.Pow(10, part.Length)), isNegative ? $"({Text(farther)}, {Text(nearer)})" : $"({Text(nearer)}, {Text(farther)})");

        string Text(BigInteger n)
        {
            var (before, after) = BigInteger.DivRem(n, BigInteger.Pow(10, places));
            return $"{(isNegative && !n.IsZero ? "-" : "")}{before}.{after.ToString().PadLeft(places, '0')}";
        }
    }

    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
}
