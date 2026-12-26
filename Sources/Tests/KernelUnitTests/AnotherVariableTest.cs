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

/// <summary>Claims about t and not x: which are read, and that the answer says so.</summary>
public class AnotherVariableTest
{
    private static string Check(string request) => AnotherVariable.Check(request, Claims.Check);

    /// <summary>The answer is that to the claim with x, and a note.</summary>
    [Theory]
    [InlineData("t", """{"antiderivative": "t^2", "of": "2t", "for_all": ["t"]}""", """{"antiderivative": "x^2", "of": "2x", "for_all": ["x"]}""", "proved")]
    [InlineData("t", """{"antiderivative": "t^2", "of": "3*t", "for_all": ["t"]}""", """{"antiderivative": "x^2", "of": "3*x", "for_all": ["x"]}""", "refuted")]
    [InlineData("t", """{"antiderivative": "tan(t)", "of": "sec(t)**2", "for_all": ["t"]}""", """{"antiderivative": "tan(x)", "of": "sec(x)**2", "for_all": ["x"]}""", "proved")]
    [InlineData("s", """{"for_all": ["s"], "of": "sin(s)*exp(s)", "antiderivative": "exp(s)*(sin(s) - cos(s))/2"}""", """{"for_all": ["x"], "of": "sin(x)*exp(x)", "antiderivative": "exp(x)*(sin(x) - cos(x))/2"}""", "proved")]
    [InlineData("a", """{"antiderivative": "a^2/2", "of": "a", "for_all": ["a"]}""", """{"antiderivative": "x^2/2", "of": "x", "for_all": ["x"]}""", "proved")]
    [InlineData("T", """{"antiderivative": "ln(T)", "of": "1/T", "for_all": ["T"]}""", """{"antiderivative": "ln(x)", "of": "1/x", "for_all": ["x"]}""", "proved")]
    [InlineData("u", """{"antiderivative": "atan(u)", "of": "1/(1 + u^2)", "for_all": ["u"]}""", """{"antiderivative": "arctan(x)", "of": "1/(1 + x^2)", "for_all": ["x"]}""", "proved")]
    [InlineData("t", """{"antiderivative": "5", "of": "0", "for_all": ["t"]}""", """{"antiderivative": "5", "of": "0", "for_all": ["x"]}""", "proved")]
    [InlineData("t", """{"antiderivative": "t2", "of": "1", "for_all": ["t"]}""", """{"antiderivative": "t2", "of": "1", "for_all": ["x"]}""", "declined")]
    [InlineData("t", """{"integral_of": "ln(t)", "from": "1", "to": "e", "is": "1", "antiderivative": "t*ln(t) - t"}""", """{"integral_of": "ln(x)", "from": "1", "to": "e", "is": "1", "antiderivative": "x*ln(x) - x"}""", "proved")]
    [InlineData("t", """{"integral_of": "t*t", "from": "0", "to": "3", "is": "9", "antiderivative": "t^3/3"}""", """{"integral_of": "x*x", "from": "0", "to": "3", "is": "9", "antiderivative": "x^3/3"}""", "proved")]
    [InlineData("t", """{"integral_of": "1/t", "from": "-1", "to": "1", "is": "none", "pole": "0"}""", """{"integral_of": "1/x", "from": "-1", "to": "1", "is": "none", "pole": "0"}""", "proved")]
    // With conditions, inequalities and sets of solutions.
    [InlineData("t", """{"antiderivative": "ln(t - 1)", "of": "1/(t - 1)", "for_all": ["t"], "if": ["t > 1", "t^2 != 9"]}""", """{"antiderivative": "ln(x - 1)", "of": "1/(x - 1)", "for_all": ["x"], "if": ["x > 1", "x^2 != 9"]}""", "proved")]
    [InlineData("t", """{"antiderivative": "sqrt(t^2)", "of": "1", "for_all": ["t"], "if": ["t < 0"]}""", """{"antiderivative": "sqrt(x^2)", "of": "1", "for_all": ["x"], "if": ["x < 0"]}""", "refuted")]
    [InlineData("t", """{"antiderivative": "5", "of": "0", "for_all": ["t"], "if": ["t > 0", 7]}""", """{"antiderivative": "5", "of": "0", "for_all": ["x"], "if": ["x > 0", 7]}""", "declined")]
    [InlineData("a", """{"left": "a^4 + 1", "relation": ">", "right": "a", "for_all": ["a"]}""", """{"left": "x^4 + 1", "relation": ">", "right": "x", "for_all": ["x"]}""", "proved")]
    [InlineData("t", """{"integral_of": "exp(-t)", "from": "0", "to": "infinity", "is": "1", "antiderivative": "-exp(-t)"}""", """{"integral_of": "exp(-x)", "from": "0", "to": "infinity", "is": "1", "antiderivative": "-exp(-x)"}""", "proved")]
    [InlineData("t", """{"left": "t^2", "relation": ">=", "right": "2", "solution": ["(-infinity, -sqrt(2)]", "[sqrt(2), infinity)"]}""", """{"left": "x^2", "relation": ">=", "right": "2", "solution": ["(-infinity, -sqrt(2)]", "[sqrt(2), infinity)"]}""", "proved")]
    [InlineData("t", """{"left": "2", "relation": "=", "right": "t", "solution": ["3"]}""", """{"left": "2", "relation": "=", "right": "x", "solution": ["3"]}""", "refuted")]
    [InlineData("t", """{"integral_of": "1", "from": "0", "to": "1", "is": "1", "antiderivative": "t"}""", """{"integral_of": "1", "from": "0", "to": "1", "is": "1", "antiderivative": "x"}""", "proved")]
    public void Read(string letter, string request, string withX, string status)
    {
        var expected = JsonNode.Parse(Claims.Check(withX))!;
        expected["note"] = $"In this answer x stands for {letter}";
        Assert.Equal(status, (string?)expected["status"]);
        Assert.Equal(expected.ToJsonString(), JsonNode.Parse(Check(request))!.ToJsonString());
    }

    /// <summary>It is in doubt what the variable is, or there is nothing to change. The kernel gets the request as it is.</summary>
    [Theory]
    // Several letters without x, or a letter that the list lacks.
    [InlineData("""{"antiderivative": "a*t", "of": "a", "for_all": ["t", "a"]}""")]
    [InlineData("""{"antiderivative": "a*t", "of": "a", "for_all": ["t"]}""")]
    [InlineData("""{"antiderivative": "t", "of": "1", "for_all": []}""")]
    [InlineData("""{"antiderivative": "t", "of": "1", "for_all": ["t", "t"]}""")]
    // Both x and t.
    [InlineData("""{"antiderivative": "x*t", "of": "x", "for_all": ["t"]}""")]
    [InlineData("""{"antiderivative": "x", "of": "1", "for_all": ["t"]}""")]
    [InlineData("""{"antiderivative": "X*t", "of": "X", "for_all": ["t"]}""")]
    [InlineData("""{"antiderivative": "x^2", "of": "2x", "for_all": ["x"]}""")]
    [InlineData("""{"integral_of": "2t", "from": "0", "to": "1", "is": "1", "antiderivative": "x^2"}""")]
    [InlineData("""{"integral_of": "2x", "from": "0", "to": "1", "is": "1", "antiderivative": "t^2"}""")]
    [InlineData("""{"integral_of": "2t", "from": "0", "to": "x", "is": "1", "antiderivative": "t^2"}""")]
    // Two letters in an integral, or one in an end or in the value.
    [InlineData("""{"integral_of": "a*t", "from": "0", "to": "1", "is": "1", "antiderivative": "a*t^2/2"}""")]
    [InlineData("""{"integral_of": "2t", "from": "0", "to": "1", "is": "1", "antiderivative": "u^2"}""")]
    [InlineData("""{"integral_of": "2t", "from": "0", "to": "t", "is": "1", "antiderivative": "t^2"}""")]
    [InlineData("""{"integral_of": "1", "from": "0", "to": "1", "is": "t"}""")]
    // The same in a condition, an inequality, and a set of solutions.
    [InlineData("""{"antiderivative": "t^2", "of": "2t", "for_all": ["t"], "if": ["x > 0"]}""")]
    [InlineData("""{"antiderivative": "t^2", "of": "2t", "for_all": ["t"], "if": ["a > 0"]}""")]
    [InlineData("""{"left": "t^2", "relation": ">=", "right": "a", "for_all": ["t"]}""")]
    [InlineData("""{"left": "t^2", "relation": ">=", "right": "x", "for_all": ["t"]}""")]
    [InlineData("""{"left": "t^2", "relation": ">", "right": "a", "solution": ["3"]}""")]
    [InlineData("""{"left": "t^2", "relation": ">", "right": "2", "solution": ["(t, infinity)"]}""")]
    [InlineData("""{"left": "t^2", "relation": ">", "right": "2", "solution": ["(x, infinity)"]}""")]
    [InlineData("""{"left": "1", "relation": ">", "right": "2", "solution": []}""")]
    [InlineData("""{"left": "t", "relation": ">", "right": "2", "solution": ["(2, infinity)"], "for_all": ["t"]}""")]
    // What is no letter for a number, or could be a*sin(a).
    [InlineData("""{"antiderivative": "i^2", "of": "2i", "for_all": ["i"]}""")]
    [InlineData("""{"antiderivative": "e^2", "of": "2e", "for_all": ["e"]}""")]
    [InlineData("""{"antiderivative": "t1^2", "of": "2*t1", "for_all": ["t1"]}""")]
    [InlineData("""{"antiderivative": "t^2", "of": "2t", "for_all": ["2t"]}""")]
    [InlineData("""{"antiderivative": "t^2", "of": "2t", "for_all": [["t"]]}""")]
    [InlineData("""{"antiderivative": "t^2", "of": "2t", "for_all": "t"}""")]
    [InlineData("""{"antiderivative": "asin(a)", "of": "1/sqrt(1 - a^2)", "for_all": ["a"]}""")]
    // Other claims, which have t as it is, and what is no request.
    [InlineData("""{"left": "2t", "relation": "=", "right": "t + t", "for_all": ["t"]}""")]
    [InlineData("""{"left": "sqrt(t^2)", "relation": "=", "right": "t", "for_all": ["t"], "if": ["t > 0"]}""")]
    [InlineData("""{"left": "t", "relation": ">", "right": "2"}""")]
    [InlineData("""{"polynomial": "t^2", "over": "real", "roots": ["0"]}""")]
    [InlineData("""{"integral_of": "2t", "from": "0", "to": "1", "is": "1", "antiderivative": "t^2", "for_all": ["t"]}""")]
    [InlineData("""{"antiderivative": "t^2", "of": "2t", "for_all": ["t"], "for_all": ["t"]}""")]
    [InlineData("""{"antiderivative": "t^2\ud800", "of": "2t", "for_all": ["\ud800"]}""")]
    [InlineData("""{"\ud800": "t^2", "of": "2t", "for_all": ["t"]}""")]
    [InlineData("not JSON")]
    public void NotRead(string request)
    {
        var asked = new List<string>();
        Assert.Equal(Claims.Check(request), AnotherVariable.Check(request, given => { asked.Add(given); return Claims.Check(given); }));
        Assert.Equal([request], asked);
    }
}
