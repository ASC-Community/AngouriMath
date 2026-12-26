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

/// <summary>Arguments that a language model has run together: which are taken apart, and that all others reach the kernel as they are.</summary>
public class RunTogetherTest
{
    private static string Check(string request) => RunTogether.Check(request, Claims.Check);

    private const string OfLn = """{"status":"proved","claim":"for every real x for which F = x*ln(x) - x, its derivative F' by the rules and f = ln(x) have a value: F' = f",""";

    // The forms of the 178 requests, with a shorter F and f.
    [Theory]
    [InlineData("""{"antiderivative": "x*ln(x) - x</antiderivative>\n<parameter name=\"of\">ln(x)", "for_all": ["x"]}""", "")]
    [InlineData("""{"antiderivative": "x*ln(x) - x</parameter>\n<parameter name=\"of\">ln(x)", "for_all": ["x"]}""", "")]
    [InlineData("""{"for_all": ["x"], "antiderivative": "x*ln(x) - x</antiderivative>\n<parameter name=\"of\"> ln(x)</parameter>\n"}""", "")]
    [InlineData("""{"antiderivative": "x*ln(x) - x</antiderivative>\n<of>ln(x)</of>\n<for_all>[\"x\"]</for_all>\n"}""", """, "for_all": ["x"]""")]
    [InlineData("""{"antiderivative": "x*ln(x) - x</antiderivative>\n<of>ln(x)</of>\n<for_all>[\"x\"]</for_all>\n</invoke>\n"}""", """, "for_all": ["x"]""")]
    [InlineData("""{"antiderivative": "x*ln(x) - x</antiderivative>\n<parameter name=\"of\">ln(x)</parameter>\n<parameter name=\"for_all\">[\"x\"]</parameter>\n</invoke>\n"}""", """, "for_all": ["x"]""")]
    [InlineData("""{"antiderivative": "x*ln(x) - x</antiderivative>\n<parameter name=\"of\">ln(x)</parameter>\n<parameter name=\"for_all\">[\"x\"]"}""", """, "for_all": ["x"]""")]
    [InlineData("""{"antiderivative": "x*ln(x) - x</antiderivative><of>ln(x)</of><for_all>x"}""", """, "for_all": "x" """)]
    public void TakenApart(string request, string more)
    {
        var answer = Check(request);
        Assert.StartsWith(OfLn, answer);
        Assert.Equal($"\"antiderivative\" held more than one argument. This was split off: \"of\": \"ln(x)\"{more.TrimEnd()}. Send each argument by itself", (string?)JsonNode.Parse(answer)!["note"]);
        Assert.StartsWith("""{"status":"declined",""", Claims.Check(request));
    }

    /// <summary>Whatever the verdict is, the answer has each part: in the claim, or in the note.</summary>
    [Theory]
    [InlineData("""{"antiderivative": "x^2</antiderivative><parameter name=\"of\">3x", "for_all": ["x"]}""", "refuted", "F = x*x", "f = 3*x", "\"of\": \"3x\"")]
    [InlineData("""{"left": "a + 1</left><parameter name=\"right\">1 + a", "relation": "=", "for_all": ["a"]}""", "proved", "x, a", "a + 1 = 1 + a", "\"right\": \"1 + a\"")]
    [InlineData("""{"left": "1/3</left><parameter name=\"relation\">=</parameter><parameter name=\"right\">0.33"}""", "refuted", "1/3 = 33/100", "", "\"relation\": \"=\", \"right\": \"0.33\"")]
    [InlineData("""{"polynomial": "x^2 - a</polynomial><over>complex</over><roots>[\"sqrt(a)\", \"-sqrt(a)\"]</roots>"}""", "proved", "x^2 - a = 0", "sqrt(a); -sqrt(a)", "\"over\": \"complex\", \"roots\": [\"sqrt(a)\",\"-sqrt(a)\"]")]
    [InlineData("""{"integral_of": "ln(x)", "from": "1", "to": "e", "is": "1</is>\n<parameter name=\"antiderivative\">x*ln(x) - x"}""", "proved", "ln(x)", "is 1", "\"antiderivative\": \"x*ln(x) - x\"")]
    [InlineData("""{"integral_of": "ln(x)", "from": "1", "to": "e</to>\n<parameter name=\"is\">1"}""", "unknown", "from 1 to exp(1)", "is 1", "\"is\": \"1\"")]
    [InlineData("""{"antiderivative": "x</antiderivative>\n<parameter name=\"of\">ln x", "for_all": ["x"]}""", "declined", "'ln' is not known here", "", "\"of\": \"ln x\"")]
    [InlineData("""{"left": "1</left><parameter name=\"relation\"><</parameter><parameter name=\"right\">2"}""", "proved", "1 < 2", "", "\"relation\": \"<\", \"right\": \"2\"")]
    [InlineData("""{"left": "sqrt(x^2)</left>\n<parameter name=\"right\">x", "relation": "=", "for_all": ["x"], "if": ["x > 0"]}""", "proved", "with x > 0 for", "sqrt(x*x) = x", "\"right\": \"x\"")]
    [InlineData("""{"left": "sqrt(x^2)</left>\n<relation>=</relation>\n<right>-x</right>\n<for_all>[\"x\"]</for_all>\n<if>[\"x<0\", \"x > -1\"]</if>"}""", "proved", "with x < 0 and x > -1 for", "", "\"relation\": \"=\", \"right\": \"-x\", \"for_all\": [\"x\"], \"if\": [\"x<0\",\"x > -1\"]")]
    [InlineData("""{"left": "x</left>\n<parameter name=\"right\">0</parameter>\n<parameter name=\"solution\">[\"(-infinity, 0)\"]", "relation": "<"}""", "proved", "exactly the numbers in: (-infinity, 0)", "", "\"right\": \"0\", \"solution\": [\"(-infinity, 0)\"]")]
    [InlineData("""{"antiderivative": "ln(x - 1)", "of": "1/(x - 1)", "if": "[\"x > 1\"]</if>\n<parameter name=\"for_all\">[\"x\"]"}""", "proved", "with x > 1 for", "", "\"for_all\": [\"x\"]")]
    [InlineData("""{"antiderivative": "x</antiderivative>\n<parameter name=\"of\">1"}""", "declined", "\\\"for_all\\\"", "", "\"of\": \"1\"")]
    public void WhatWasReadIsInTheAnswer(string request, string status, string one, string two, string split)
    {
        var answer = Check(request);
        Assert.StartsWith($$"""{"status":"{{status}}",""", answer);
        Assert.Contains(one, answer);
        Assert.Contains(two, answer);
        Assert.Contains($"This was split off: {split}. Send each argument by itself", (string?)JsonNode.Parse(answer)!["note"]);
    }

    /// <summary>These are not of the form, or it is not sure where a part belongs. The kernel declines them, and the answer is as it gives it.</summary>
    [Theory]
    // The next argument is there already, also twice in the text itself.
    [InlineData("""{"antiderivative": "x</antiderivative>\n<parameter name=\"of\">1", "of": "2", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative>\n<parameter name=\"of\">1", "of": "1", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative>\n<of>1</of><of>1</of>", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative>\n<antiderivative>x^2</antiderivative>", "of": "1", "for_all": ["x"]}""")]
    // A name that no tool has, or that is not one for this claim.
    [InlineData("""{"antiderivative": "x</antiderivative>\n<parameter name=\"off\">1", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative>\n<parameter name=\"right\">1", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative>\n<antiderivative_placeholder>\n</antiderivative_placeholder>\n<of>1</of>\n<for_all>[\"x\"]</for_all>\n"}""")]
    [InlineData("""{"antiderivative": "x</antiderivative>\n<parameter name=\"of\">1", "for_all": ["x"], "note": "1"}""")]
    // The end is that of something else.
    [InlineData("""{"antiderivative": "x</antichderivative>\n<parameter name=\"of\">1", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</of>\n<parameter name=\"of\">1", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative>\n<of>1</for_all>", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative>\n<parameter name=\"of\">1</of>", "for_all": ["x"]}""")]
    // Something else is before, between or after them.
    [InlineData("""{"antiderivative": "x</antiderivative>", "of": "1", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative>\nof: 1", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative> and <parameter name=\"of\">1", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "<antiderivative>x</antiderivative>\n<parameter name=\"of\">1", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative>\n<parameter name=\"of\">1</parameter>\n+ x", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative>\n<parameter name=\"of\">1</parameter></invoke>\n<invoke>", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative>\n<parameter name=\"of\" type=\"text\">1", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative>\n<parameter name=\"of\">1 <b>and</b>", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative>\n<parameter name=\"of\">1 <of>2", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative>\n<of>1 <parameter name=\"for_all\">x</of>"}""")]
    // Two arguments have others in them, one is in a list, a name is there twice, or it is no request at all.
    [InlineData("""{"antiderivative": "x</antiderivative><of>1", "for_all": "x</for_all>"}""")]
    [InlineData("""{"polynomial": "x", "over": "real", "roots": ["0</roots><if>[]"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative><of>1", "for_all": ["x"], "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative><of>\ud800", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "x</antiderivative><of>1", "for_all": ["x"]""")]
    [InlineData("""["x</antiderivative><of>1"]""")]
    [InlineData("""{"left": "1", "relation": "=", "right": "1"}""")]
    [InlineData("</")]
    public void NotTakenApart(string request)
    {
        var asked = new List<string>();
        Assert.Equal(Claims.Check(request), RunTogether.Check(request, given => { asked.Add(given); return Claims.Check(given); }));
        Assert.Equal([request], asked);
        if (request.Contains("</")) Assert.StartsWith("""{"status":"declined",""", Check(request));
    }

    /// <summary>A text with many spaces or letters is not looked at again and again: that would take minutes here.</summary>
    [Theory]
    [InlineData("", " ", "a")] [InlineData("", " ", "<")] [InlineData("<of>", " ", "<")] [InlineData("<of>1</of>", " ", "a")] [InlineData("", "<of>", "")] [InlineData("<of>1</of></invoke>", " ", "a")] [InlineData("<of>", "<a", "")] [InlineData("<of>", "< ", "<b>")]
    public void ALongTextIsReadOnce(string before, string many, string after)
    {
        var request = $$"""{"antiderivative": "x</antiderivative>{{before}}{{string.Concat(Enumerable.Repeat(many, 2_000_000 / many.Length))}}{{after}}", "for_all": ["x"]}""";
        Assert.StartsWith("""{"status":"declined",""", Check(request));
    }
}
