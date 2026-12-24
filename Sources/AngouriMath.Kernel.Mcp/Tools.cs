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
/// There are two tools and not one, as the schema then says which names go together, and not every client takes a schema with alternatives.
/// The arguments of each are a request as <see cref="Json.Claims"/> reads it.
/// </remarks>
internal static class Tools
{
    public const string Instructions =
        "Checks claims about mathematics by proof, not by rounding. It computes no answers: work one out, then check it here before you state it.";

    private const string Verdicts =
        """


        The status of the answer:
        - proved: the claim is true.
        - refuted: the claim is false; "reason" says why.
        - unknown: not decided. This does NOT mean false.
        - declined: the request was not understood or is too large; "reason" says what is wrong.
        "claim" is what was checked: make sure it is what you meant.
        """;

    private const string Comparison =
        """
        Check whether two real numbers are equal, or which is larger. Example: {"left": "e^pi", "relation": ">", "right": "pi^e"}

        A number is written with fractions, decimals, + - * / ^ ( ), pi, e, sqrt, exp, ln, sin, cos, tan, arcsin, arccos, arctan. No variables. Write 2*10^(-3) for 2e-3 and ln(x)/ln(10) for log10(x). In "claim" some are written with others: a^b as exp(b*ln(a)), tan(x) as sin(x)/cos(x), arcsin and arccos with arctan.
        """;

    private const string Roots =
        """
        Check that a list holds all the different roots of a polynomial in x with rational coefficients, and nothing else. Example: {"polynomial": "x^3 - 2", "over": "real", "roots": ["(1, 2)"]}

        A root is a number with at most one square root, such as "(1 - sqrt(5))/2", and over complex also with i. Or, over real, it is an interval "(a, b)" between fractions that holds exactly one root; next to an interval the other roots are fractions or intervals. [] claims that there are none.
        """;

    public static readonly string[] Names = ["check_comparison", "check_roots"];

    public static JsonArray List() =>
    [
        Tool(Names[0], Comparison, new()
        {
            ["left"] = Text(),
            ["relation"] = Text("=", "!=", "<", ">", "<=", ">="),
            ["right"] = Text()
        }),
        Tool(Names[1], Roots, new()
        {
            ["polynomial"] = Text(),
            ["over"] = Text("real", "complex"),
            ["roots"] = new JsonObject { ["type"] = "array", ["items"] = Text() }
        })
    ];

    private static JsonObject Tool(string name, string description, JsonObject properties) => new()
    {
        ["name"] = name,
        ["description"] = description + Verdicts,
        ["inputSchema"] = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = Strings(properties.Select(property => property.Key)),
            ["additionalProperties"] = false
        },
        // So that a client need not ask the user before each call.
        ["annotations"] = new JsonObject { ["readOnlyHint"] = true, ["openWorldHint"] = false }
    };

    private static JsonObject Text(params string[] oneOf)
    {
        var text = new JsonObject { ["type"] = "string" };
        if (oneOf.Length > 0) text["enum"] = Strings(oneOf);
        return text;
    }

    private static JsonArray Strings(IEnumerable<string> texts) => [.. texts.Select(text => JsonValue.Create(text))];
}
