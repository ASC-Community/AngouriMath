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

/// <summary>What a declined request says about brackets, and about letters that the list lacks.</summary>
public class ReasonsTest
{
    private static string? Reason(string request)
    {
        var answer = JsonNode.Parse(Reasons.Check(request, Claims.Check))!;
        Assert.Equal(["status", "reason"], answer.AsObject().Select(member => member.Key));
        Assert.Equal("declined", (string?)answer["status"]);
        return (string?)answer["reason"];
    }

    private static string Equal(string left, string right = "x", string forAll = """["x"]""") => $$"""{"left": "{{left}}", "relation": "=", "right": "{{right}}", "for_all": {{forAll}}}""";

    [Theory]
    [InlineData("(x + 1", "\"left\" lacks a ')': the '(' at position 1 is not closed: '(x + 1'")]
    [InlineData("ln(sin(x) + 1", "\"left\" lacks a ')': the '(' at position 3 is not closed: '(sin(x) + 1'")]
    [InlineData("x*(1 + ln(sin(x) + 1", "\"left\" lacks 2 ')': the '(' at position 10 is not closed: '(sin(x) + 1'")]
    [InlineData("x*(1 + x + 2*x + 3*x + 4*x + 5*x + 6*x + 7*x", "\"left\" lacks a ')': the '(' at position 3 is not closed: '(1 + x + 2*x + 3*x + 4*x + 5*x + 6*x + 7...'")]
    [InlineData("(x + 1))*2", "\"left\" has a ')' at position 8 that no '(' belongs to: '(x + 1))'")]
    [InlineData("1 + x + 2*x + 3*x + 4*x + 5*x + 6*x + 7*x)", "\"left\" has a ')' at position 42 that no '(' belongs to: '...+ x + 2*x + 3*x + 4*x + 5*x + 6*x + 7*x)'")]
    public void ABracket(string text, string reason) => Assert.Equal(reason, Reason(Equal(text)));

    [Fact] public void ABracketInAnotherPart()
    {
        Assert.StartsWith("\"right\" lacks a ')': ", Reason(Equal("x", "(x")));
        Assert.StartsWith("\"roots\" lacks a ')': ", Reason("""{"polynomial": "x^2 - 2", "over": "real", "roots": ["sqrt(2)", "-sqrt(2"]}"""));
        Assert.StartsWith("\"antiderivative\" has a ')' at position 2 ", Reason("""{"integral_of": "1", "from": "0", "to": "1", "is": "1", "antiderivative": "x)"}"""));
    }

    [Theory]
    [InlineData("a*x", """["x"]""", """ is ["x"] and lacks a. If this is a letter of the problem, write "for_all": ["x","a"]. If""")]
    [InlineData("b*x + a*b - c", """["x", "c"]""", """ is ["x","c"] and lacks b, a. If these are letters of the problem, write "for_all": ["x","c","b","a"]. If""")]
    [InlineData("x + 0*a^2", """["x"]""", """ is ["x"] and lacks a. If this is a letter of the problem, write "for_all": ["x","a"]: that is proved. If""")]
    [InlineData("t", "[]", """ is [] and lacks t. If this is a letter of the problem, write "for_all": ["t"]. If""")]
    public void LettersThatAreMissing(string left, string forAll, string reason) => Assert.Equal("\"for_all\"" + reason + " one is short for something, write that instead", Reason(Equal(left, forAll: forAll)));

    [Fact] public void LettersInAnAntiderivative()
        => Assert.StartsWith("\"for_all\"" + """ is ["x"] and lacks a, b. If these are letters of the problem, write "for_all": ["x","a","b"]: that is proved. If""", Reason("""{"antiderivative": "a*x^2/2 + b*x", "of": "a*x + b", "for_all": ["x"]}"""));

    [Fact] public void InAList()
    {
        Assert.StartsWith("\"for_all\"" + """ is ["x"] and lacks a. If this is a letter of the problem, write "for_all": ["x","a"]. If""", Reason("""{"left": "sqrt(x^2)", "relation": "=", "right": "x", "for_all": ["x"], "if": ["x > a^2"]}"""));
        // The kernel reads each side by itself, so its reason is short.
        Assert.Equal("' (1' ends too early", Reason("""{"left": "x", "relation": "=", "right": "x", "for_all": ["x"], "if": ["x > (1"]}"""));
        Assert.StartsWith("\"left\" has a ')' at position 2 ", Reason("""{"left": "x)", "relation": ">", "right": "1", "solution": ["(1, infinity)"]}"""));
    }

    /// <summary>The reason of the kernel says it better, or it is about something else.</summary>
    [Theory]
    [InlineData("x +", """["x"]""")] [InlineData("(x + )", """["x"]""")] [InlineData("(x + )*2)", """["x"]""")] [InlineData("(x +* (2)", """["x"]""")] [InlineData("+ (x))", """["x"]""")] [InlineData("(x))(", """["x"]""", false)] [InlineData("d/dx(x^2)", """["x"]""")]
    [InlineData("T with T = x", """["x"]""")] [InlineData("cbrt(a)", """["x"]""")] [InlineData("a*x", "\"x\"")] [InlineData("log(x)", """["x"]""")] [InlineData("i*x", """["x"]""")] [InlineData("a", """["x", "x"]""")] [InlineData("a*x", """["x", "a^2"]""")]
    public void AsTheKernelSaysIt(string left, string forAll, bool isSame = true)
        => Assert.Equal(isSame, Claims.Check(Equal(left, forAll: forAll)) == Reasons.Check(Equal(left, forAll: forAll), Claims.Check));

    [Theory]
    [InlineData("""{"left": "a", "relation": "=", "right": "1"}""")] [InlineData("""{"integral_of": "a*x", "from": "0", "to": "1", "is": "1"}""")] [InlineData("""{"left": "1", "relation": "=", "right": "1"}""")] [InlineData("(")]
    public void OtherRequests(string request) => Assert.Equal(Claims.Check(request), Reasons.Check(request, Claims.Check));
}
