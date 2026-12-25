//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json.Nodes;
using AngouriMath.Kernel.Json;
using AngouriMath.Kernel.Mcp;
using Xunit;

namespace AngouriMath.KernelTests;

/// <summary>What the reason says when a rounded root is refuted.</summary>
public class RoundedRootsTest
{
    private static string Request(string polynomial, string roots, string over = "real") => $$"""{"polynomial": "{{polynomial}}", "over": "{{over}}", "roots": {{roots}}}""";
    private static string? Reason(string answer) => (string?)JsonNode.Parse(answer)!["reason"];

    private static string? Added(string polynomial, string roots)
    {
        var (before, after) = (Claims.Check(Request(polynomial, roots)), RoundedRoots.Check(Request(polynomial, roots), Claims.Check));
        // Only the reason gets longer.
        var json = JsonNode.Parse(after)!;
        json["reason"] = Reason(before);
        Assert.Equal(JsonNode.Parse(before)!.ToJsonString(), json.ToJsonString());
        Assert.StartsWith("""{"status":"refuted",""", after);
        Assert.StartsWith($"{Reason(before)}. If it is rounded, write an interval for it", Reason(after));
        return Reason(after)![$"{Reason(before)}. If it is rounded, write an interval for it".Length..];
    }

    [Theory]
    [InlineData("x^3 - 2", """["1.2599"]""", """["(1.2598, 1.2600)"]""")]
    [InlineData("x^3 - 2", """["1.2599210498948731648"]""", """["(1.2599, 1.2600)"]""")]
    [InlineData("x^3 + 2", """["-1.25992104989"]""", """["(-1.2600, -1.2599)"]""")]
    [InlineData("x^3 - 2", """[" 1.26 "]""", """["(1.25, 1.27)"]""")]
    [InlineData("x^3 - 2", """["1.3"]""", """["(1.2, 1.4)"]""")]
    [InlineData("x^3 - 2000", """["12.6"]""", """["(12.5, 12.7)"]""")]
    // The root is 0.00125992... There are four digits that are not 0.
    [InlineData("10^9*x^3 - 2", """["0.00125992105"]""", """["(0.001259, 0.001260)"]""")]
    // The first one is a root and stays.
    [InlineData("(x - 1.25)*(x^2 - 2)", """["1.25", "1.41421356", "-1.41421356"]""", """["1.25","(1.4142, 1.4143)","(-1.4143, -1.4142)"]""")]
    [InlineData("(x^2 - 2)*(x^3 - 2)", """["sqrt(2)", "1.2599", "-sqrt(2)"]""", """["sqrt(2)","(1.2598, 1.2600)","-sqrt(2)"]""")]
    [InlineData("(x^2 - 2)*(x - 3)", """["(1, 2)", "3", "-1.414"]""", """["(1, 2)","3","(-1.415, -1.413)"]""")]
    // -1 is not rounded to -0.9, and an interval is without its ends.
    [InlineData("(3*x - 1)*(x + 1)", """["0.3", "-0.9"]""", """["(0.2, 0.4)","(-1.0, -0.8)"]""", false)]
    public void AnInterval(string polynomial, string roots, string proposed, bool isProved = true)
    {
        var added = Added(polynomial, roots);
        if (isProved) Assert.Equal($". This is proved: \"roots\": {proposed}", added);
        else Assert.StartsWith($". But \"roots\": {proposed} is refuted too: ", added);
        Assert.StartsWith($$"""{"status":"{{(isProved ? "proved" : "refuted")}}",""", Claims.Check(Request(polynomial, proposed)));
    }

    [Theory]
    [InlineData("x^2 - 2", """["1.4142"]""", """. But "roots": ["(1.4141, 1.4143)"] is refuted too: there are 2 different real roots, and 1 are given""")]
    [InlineData("x^2 - 2", """["1.4", "1.5"]""", """. But "roots": ["(1.3, 1.5)","(1.4, 1.6)"] is refuted too: """)]
    [InlineData("x^3 - 2", """["1.7"]""", """. But "roots": ["(1.6, 1.8)"] is refuted too: (8/5, 9/5) holds 0 different roots""")]
    [InlineData("(x^2 - 2)*(x^3 - 2)", """["sqrt(2)", "-sqrt(2)", "1.2599", "1.2"]""", """. But "roots": ["sqrt(2)","-sqrt(2)","(1.2598, 1.2600)","(1.1, 1.3)"] is refuted too: (6299/5000, 63/50) and (11/10, 13/10) overlap""")]
    [InlineData("x^3 - 2", """["(3, 4)", "1.2599"]""", """. But "roots": ["(3, 4)","(1.2598, 1.2600)"] is refuted too: (3, 4) holds 0 different roots""")]
    public void IfThatIsNotEnough(string polynomial, string roots, string added) => Assert.StartsWith(added, Added(polynomial, roots));

    [Fact] public void IfTheKernelDoesNotReadIt()
    {
        var answers = new Queue<string>(["""{"status":"refuted","reason":"3/2 is not a root","claim":"c"}""", """{"status":"declined","reason":"too long"}"""]);
        Assert.Equal("""{"status":"refuted","reason":"3/2 is not a root. If it is rounded, write an interval for it. But \"roots\": [\"(1.4, 1.6)\"] is declined: too long","claim":"c"}""",
            RoundedRoots.Check(Request("x^3 - 2", """["1.5"]"""), _ => answers.Dequeue()));
    }

    /// <summary>Here the answer is that of the kernel: the claim is not refuted for a decimal, or there can be no interval.</summary>
    [Theory]
    [InlineData("""{"polynomial": "x^3 - 2", "over": "real", "roots": ["(1, 2)"]}""")]
    [InlineData("""{"polynomial": "2x - 1", "over": "real", "roots": ["0.5"]}""")]
    [InlineData("""{"polynomial": "(2x - 1)*x", "over": "real", "roots": ["0.5"]}""")]
    [InlineData("""{"polynomial": "x - 1", "over": "real", "roots": ["2", "1.1"]}""")]
    [InlineData("""{"polynomial": "x - 1", "over": "real", "roots": ["0.0"]}""")]
    [InlineData("""{"polynomial": "x^3 - 2", "over": "real", "roots": ["126/100"]}""")]
    [InlineData("""{"polynomial": "x^3 - 2", "over": "complex", "roots": ["1.2599"]}""")]
    [InlineData("""{"polynomial": "x^3 - a", "over": "real", "roots": ["1.2599"]}""")]
    [InlineData("""{"polynomial": "x^3 - 2", "over": "real", "roots": ["1.2599"], "factors": []}""")]
    [InlineData("""{"polynomial": "0*x", "over": "real", "roots": ["1.2599"]}""")]
    [InlineData("""{"left": "1.2599^3", "relation": "=", "right": "2"}""")]
    [InlineData("not JSON")]
    public void NothingToAdd(string request) => Assert.Equal(Claims.Check(request), RoundedRoots.Check(request, Claims.Check));

    /// <summary>The kernel is asked once more, and not once for each root.</summary>
    [Fact] public void TwoQuestions()
    {
        var asked = 0;
        RoundedRoots.Check(Request("(x^2 - 2)*(x^2 - 3)*(x^2 - 5)", """["1.41", "-1.41", "1.73", "-1.73", "2.24", "-2.24"]"""), request => { asked++; return Claims.Check(request); });
        Assert.Equal(2, asked);
    }
}
