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
        - proved: the claim is true.
        - refuted: it is false; see "reason".
        - unknown: not decided. This does NOT mean false.
        - declined: not understood or too large; see "reason".
        "claim" is what was checked: is it what you meant?
        """;

    private const string Comparison =
        """
        Check whether two real numbers are equal, or which is larger. This is proved: {"left": "e^pi", "relation": ">", "right": "pi^e"}

        Use fractions, decimals, + - * / ^ ( ), pi, e, sqrt, exp, ln, sin, cos, tan, arcsin, arccos, arctan. No variables. Write 2*10^(-3) for 2e-3 and ln(x)/ln(10) for log10(x). In "claim", a^b may be written exp(b*ln(a)).
        """;

    private const string EqualForEveryX =
        """
        Check whether two expressions are equal for all x. This is proved: {"left": "sin(x)^2", "relation": "=", "right": "1 - cos(x)^2", "for all": "x"}

        "for all": "x" has to be given. It means all real x for which both sides have a value, so x/x = 1 is proved. Use pi, e, sqrt, abs, exp, ln, sin, cos, tan, arcsin, arccos, arctan, no variable but x.
        """;

    private const string Roots =
        """
        Check that a list holds all the different roots of a polynomial in x, and nothing else. This is proved: {"polynomial": "x^3 - 2", "over": "real", "roots": ["(1, 2)"]}

        A root is a number with at most one square root, such as "(1 - sqrt(5))/2", and over complex also with i. Or, over real, an interval "(a, b)" between fractions that holds exactly one root; next to an interval the other roots are fractions or intervals. [] claims there are none.
        Coefficients are rational. Over complex they and the roots may also have letters, such as a*x - b with the root b/a, and "if" lists what is not 0 or not equal: ["a != 0"].
        """;

    private const string Antiderivative =
        """
        Check an antiderivative: whether its derivative is the function "of" for all x. This is proved: {"antiderivative": "x*ln(x) - x", "of": "ln(x)", "for all": "x"}

        "for all": "x" has to be given. It means all real x for which both sides have a value: ln(x) fits 1/x for x above 0 only, and ln(abs(x)) on both sides. No + C. Use pi, e, sqrt, abs, exp, ln, sin, cos, tan, arcsin, arccos, arctan, no variable but x.
        """;

    private const string Integral =
        """
        Check a definite integral over x. This is proved: {"integral of": "ln(x)", "from": "1", "to": "e", "is": "1", "antiderivative": "x*ln(x) - x"}

        "integral of" has to be given. "antiderivative" is a help, not part of the claim; without it nothing can be proved. It needs a value everywhere from one end to the other: no poles, no jumps. Finite ends only. Use pi, e, sqrt, abs, exp, ln, sin, cos, tan, arcsin, arccos, arctan, no variable but x.
        """;

    // "for all" and "integral of" are not in the schemas but in the descriptions. In the name of a property the API of Claude takes only letters,
    // digits, "_", "." and "-". One other name there, and it refuses the request with all the tools. Such a schema is not complete: it allows other names.
    private static readonly (string Name, string Description, JsonObject Properties, string[] Optional, bool IsComplete)[] All =
    [
        ("check_comparison", Comparison, new() { ["left"] = Text(), ["relation"] = Text("=", "!=", "<", ">", "<=", ">="), ["right"] = Text() }, [], true),
        ("check_equal_for_every_x", EqualForEveryX, new() { ["left"] = Text(), ["relation"] = Text("="), ["right"] = Text() }, [], false),
        ("check_roots", Roots, new() { ["polynomial"] = Text(), ["over"] = Text("real", "complex"), ["if"] = Texts(), ["roots"] = Texts() }, ["if"], true),
        ("check_antiderivative", Antiderivative, new() { ["antiderivative"] = Text(), ["of"] = Text() }, [], false),
        ("check_integral", Integral, new() { ["from"] = Text(), ["to"] = Text(), ["is"] = Text(), ["antiderivative"] = Text() }, ["antiderivative"], false)
    ];

    public static readonly string[] Names = [.. All.Select(tool => tool.Name)];

    public static JsonArray List() => [.. All.Select(tool => Tool(tool.Name, tool.Description, tool.Properties, tool.Optional, tool.IsComplete))];

    private static JsonObject Tool(string name, string description, JsonObject properties, string[] optional, bool isComplete)
    {
        var schema = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties.DeepClone(),
            ["required"] = Strings(properties.Select(property => property.Key).Except(optional))
        };
        if (isComplete) schema["additionalProperties"] = false;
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
