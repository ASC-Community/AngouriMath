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


        The "status":
        - proved: "claim" is true. Read it: is it what you meant?
        - refuted: it is false; "reason" says where. If that is at numbers that your problem excludes, change the claim.
        - unknown: not decided. This does NOT mean false.
        - declined: not understood or too large; see "reason". Mend it and ask again.
        """;

    private const string Functions = "pi, e, sqrt, abs, exp, ln, sin, cos, tan, cot, sec, csc, arcsin, arccos, arctan, sinh, cosh, tanh, coth, sech, csch, arcsinh, arccosh, arctanh";

    private const string Comparison =
        $$"""
        Check whether two real numbers are equal, or which is larger. This is proved: {"left": "e^pi", "relation": ">", "right": "pi^e"}

        Use fractions, decimals, + - * / ^ ( ), {{Functions}}. No variables. Write 2*10^(-3) for 2e-3 and ln(x)/ln(10) for log10(x). In "claim", a^b may be written exp(b*ln(a)).
        """;

    private const string EqualForEveryX =
        $$"""
        Check whether two expressions are equal for all x, or all x, a, b, ... This is proved: {"left": "sin(x)^2", "relation": "=", "right": "1 - cos(x)^2", "for_all": ["x"]}

        "for_all" lists the variables: x and other letters, but not e or i. It means all real numbers for them for which both sides have a value, so x/x = 1 is proved. Use {{Functions}}, and x/abs(x) for sign(x).
        """;

    private const string Roots =
        """
        Check that a list holds all the different roots of a polynomial in x, and nothing else. This is proved: {"polynomial": "x^3 - 2", "over": "real", "roots": ["(1, 2)"]}

        A root is a number with at most one square root, such as "(1 - sqrt(5))/2", and over complex also with i. Or, over real, an interval "(a, b)" between fractions that holds exactly one root, and that one is in no other interval and not given as a number too. [] claims there are none.
        Coefficients are rational. They and the roots may also have letters, such as a*x - b with the root b/a, but then no root is an interval. "if" lists what the letters have to be: ["a != 0"], and over real also ["a > 0", "b <= c"].
        """;

    private const string Antiderivative =
        $$"""
        Check an antiderivative: whether its derivative by x is the function "of". This is proved: {"antiderivative": "x*ln(x) - x", "of": "ln(x)", "for_all": ["x"]}

        "for_all" lists the variables, x first, then other letters such as a, but not e or i. It means all real numbers for them for which both have a value: ln(x) fits 1/x for x above 0 only, and ln(abs(x)) on both sides. So "proved" says nothing about an x where the antiderivative has no value. For a letter that is above 0 write a^2, in both. No + C. Use {{Functions}}, and x/abs(x) for sign(x).
        For an integral between two numbers this is not enough: use check_integral.
        """;

    private const string Integral =
        $$"""
        Check a definite integral over x. This is proved: {"integral_of": "ln(x)", "from": "1", "to": "e", "is": "1", "antiderivative": "x*ln(x) - x"}

        "antiderivative" is a help, not part of the claim; without it no value can be proved. It needs a value everywhere from one end to the other. "unknown" near some x: is there a pole or a jump? Then F(b) - F(a) is not the integral.
        With a pole there may be no integral, also no improper one. To check that, give no antiderivative: {"integral_of": "1/x", "from": "-1", "to": "1", "is": "none", "pole": "0"} is proved. "pole" is the x.
        Finite ends only. Use {{Functions}}, and x/abs(x) for sign(x). No variable but x.
        """;

    private static readonly (string Name, string Description, JsonObject Properties, string[] Optional)[] All =
    [
        ("check_comparison", Comparison, new() { ["left"] = Text(), ["relation"] = Text("=", "!=", "<", ">", "<=", ">="), ["right"] = Text() }, []),
        ("check_equal_for_every_x", EqualForEveryX, new() { ["left"] = Text(), ["relation"] = Text("="), ["right"] = Text(), ["for_all"] = Texts() }, []),
        ("check_roots", Roots, new() { ["polynomial"] = Text(), ["over"] = Text("real", "complex"), ["if"] = Texts(), ["roots"] = Texts() }, ["if"]),
        ("check_antiderivative", Antiderivative, new() { ["antiderivative"] = Text(), ["of"] = Text(), ["for_all"] = Texts() }, []),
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

    private static JsonObject Texts() => new() { ["type"] = "array", ["items"] = Text() };

    private static JsonArray Strings(IEnumerable<string> texts) => [.. texts.Select(text => JsonValue.Create(text))];
}
