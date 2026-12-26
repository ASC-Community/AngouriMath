//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json.Nodes;

namespace AngouriMath.Kernel.Mcp;

/// <summary>What a model reads about the tools. It costs tokens in every conversation, so each sentence has to earn its place.</summary>
/// <remarks>
/// There is a tool for each kind of claim and not one for all, as the schema then says which names go together, and not every client takes a
/// schema with alternatives. Each description says all that is needed for its tool, as some clients show a model only the tools that it looks for.
/// The arguments of each are a request as <see cref="Json.Claims"/> reads it.
/// </remarks>
internal static class Tools
{
    public const string Instructions =
        "Checks claims about mathematics by proof, not by rounding. It computes no answers: work one out, then check it here before you state it.";

    private const string Verdicts =
        """


        "status" is proved, refuted, unknown (this does NOT mean false) or declined (mend it as "reason" says and ask again). Read "claim": is it what you meant? If it is refuted at numbers that your problem excludes, change it.
        """;

    // What is not read is declined with a reason that says what to write.
    private const string Functions = "pi, e, sqrt, abs, exp, ln, sin, sinh, arcsin, arcsinh and the like, but not log, sign, arccot, arcsec, arccsc";

    private const string Comparison =
        $$"""
        Check whether two real numbers are equal, or which is larger. This is proved: {"left": "e^pi", "relation": ">", "right": "pi^e"}

        Use + - * / ^ ( ), decimals, {{Functions}}. No variables. In "claim", a^b may be written exp(b*ln(a)).
        """;

    private const string ForEveryX =
        $$"""
        Check an equality or inequality for all x, or all x, a, b, ... This is proved: {"left": "sqrt(x^2)", "relation": "=", "right": "x", "for_all": ["x"], "if": ["x > 0"]}

        "for_all" lists the variables: x and other letters, not e or i. The claim is about all real numbers for which "if" holds and both sides have a value, so x/x = 1 is proved. "if" lists conditions such as "a > 0", "x != 1", "c = 0". Use {{Functions}}.
        With another relation than =, x is the only letter, both sides are quotients of polynomials, and there is no "if".
        """;

    private const string Solutions =
        """
        Check that a list holds all real solutions of an inequality or equation in x, and nothing else. This is proved: {"left": "x^2", "relation": ">=", "right": "2", "solution": ["(-infinity, -sqrt(2)]", "[sqrt(2), infinity)"]}

        Both sides are quotients of polynomials with rational coefficients. "solution" lists intervals and single numbers such as "3"; [] claims there is none. An end is a number with at most one square root. For any other end write an interval around it: "((1, 2), infinity)" for x^3 > 2, not a rounded number.
        """;

    private const string Roots =
        """
        Check that a list holds all different roots of a polynomial in x, and nothing else. This is proved: {"polynomial": "(x^2 - 2)*(x^3 - 2)", "over": "real", "roots": ["sqrt(2)", "-sqrt(2)", "(5/4, 13/10)"]}

        A root is a number with at most one square root, such as "(1 - sqrt(5))/2", and over complex also with i. For any other real root write an interval "(a, b)" between fractions that holds this root only, not a rounded number. [] claims there are none.
        Coefficients are rational, or have letters, as a*x - b with the root b/a; then no root is an interval. "if" lists conditions on the letters: ["a != 0"], and over real also ["a > 0", "b <= c"].
        """;

    private const string Antiderivative =
        $$"""
        Check an antiderivative: whether its derivative by x is the function "of". This is proved: {"antiderivative": "arcsin(x/a)", "of": "1/sqrt(a^2 - x^2)", "for_all": ["x", "a"], "if": ["a > 0"]}

        "for_all" lists the variables, x first, not e or i. "if" lists conditions such as "a > 0", "x != 1", "c = 0". The claim is about all real numbers for which these hold and both functions have a value: ln(x) fits 1/x for x above 0 only, and ln(abs(x)) on both sides. So "proved" says nothing about an x where one has no value. No + C. Use {{Functions}}.
        For an integral between two numbers use check_integral.
        """;

    private const string Integral =
        $$"""
        Check a definite integral over x. This is proved: {"integral_of": "ln(x)", "from": "1", "to": "e", "is": "1", "antiderivative": "x*ln(x) - x"}

        "antiderivative" is a help, not part of the claim; without it no value is proved. Does it jump or have no value between the ends, as arctan(1/x) at 0? Then F(b) - F(a) may be wrong: add up the pieces, with limits from inside. An end can be "infinity" or "-infinity", with the limit of F there.
        With a pole there may be no integral. To check that, give no antiderivative: {"integral_of": "1/x", "from": "-1", "to": "1", "is": "none", "pole": "0"} is proved. "pole" is the x, a number: that 1/x has no integral from 1 to infinity stays unknown.
        Use {{Functions}}. No variable but x.
        """;

    private static readonly (string Name, string Description, JsonObject Properties, string[] Optional)[] All =
    [
        ("check_comparison", Comparison, new() { ["left"] = Text(), ["relation"] = Relation(), ["right"] = Text() }, []),
        ("check_for_every_x", ForEveryX, new() { ["left"] = Text(), ["relation"] = Relation(), ["right"] = Text(), ["for_all"] = Texts(), ["if"] = Texts() }, ["if"]),
        ("check_solutions", Solutions, new() { ["left"] = Text(), ["relation"] = Relation(), ["right"] = Text(), ["solution"] = Texts() }, []),
        ("check_roots", Roots, new() { ["polynomial"] = Text(), ["over"] = Text("real", "complex"), ["if"] = Texts(), ["roots"] = Texts() }, ["if"]),
        ("check_antiderivative", Antiderivative, new() { ["antiderivative"] = Text(), ["of"] = Text(), ["for_all"] = Texts(), ["if"] = Texts() }, ["if"]),
        ("check_integral", Integral, new() { ["integral_of"] = Text(), ["from"] = Text(), ["to"] = Text(), ["is"] = Text(), ["antiderivative"] = Text(), ["pole"] = Text() }, ["antiderivative", "pole"])
    ];

    public static readonly string[] Names = [.. All.Select(tool => tool.Name)];

    /// <summary>Whether some tool has all of these arguments.</summary>
    public static bool OneHas(IEnumerable<string> arguments) => All.Any(tool => arguments.All(tool.Properties.ContainsKey));

    /// <summary>Whether an argument with this name is a list.</summary>
    public static bool IsList(string argument) => All.Any(tool => (string?)tool.Properties[argument]?["type"] == "array");

    public static JsonArray List() => [.. All.Select(tool => Tool(tool.Name, tool.Description, tool.Properties, tool.Optional))];

    private static JsonObject Tool(string name, string description, JsonObject properties, string[] optional)
    {
        var schema = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties.DeepClone(),
            ["required"] = Strings(properties.Select(property => property.Key).Except(optional)),
            ["additionalProperties"] = false
        };
        return new()
        {
            ["name"] = name,
            ["description"] = description + Verdicts,
            ["inputSchema"] = schema,
            // So that a client need not ask the user before each call.
            ["annotations"] = new JsonObject { ["readOnlyHint"] = true, ["openWorldHint"] = false }
        };
    }

    private static JsonObject Text(params string[] oneOf)
    {
        var text = new JsonObject { ["type"] = "string" };
        if (oneOf.Length > 0) text["enum"] = Strings(oneOf);
        return text;
    }

    private static JsonObject Relation() => Text("=", "!=", "<", ">", "<=", ">=");

    private static JsonObject Texts() => new() { ["type"] = "array", ["items"] = Text() };

    private static JsonArray Strings(IEnumerable<string> texts) => [.. texts.Select(text => JsonValue.Create(text))];
}
