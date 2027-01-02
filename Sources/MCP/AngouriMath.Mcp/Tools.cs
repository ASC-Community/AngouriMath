//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json.Nodes;
using AngouriMath;
using AngouriMath.Core;
using AngouriMath.Core.Operations;
using AngouriMath.Extensions;
using static AngouriMath.Entity;

namespace AngouriMath.Mcp;

internal static class Tools
{
    // ---------------------------------------------------------------- schemas

    private static JsonObject Str(string desc) =>
        new() { ["type"] = "string", ["description"] = desc };

    private static JsonObject Schema(JsonObject props, params string[] required)
    {
        var req = new JsonArray();
        foreach (var r in required) req.Add(r);
        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = props,
            ["required"] = req,
        };
    }

    private static JsonObject Tool(string name, string description, JsonObject schema) => new()
    {
        ["name"] = name,
        ["description"] = description,
        ["inputSchema"] = schema,
        // Pure computation: no side effects, no network, no filesystem. Declaring this lets
        // clients auto-approve instead of prompting on every call — and a math tool that
        // costs a permission click per invocation simply will not get used.
        ["annotations"] = new JsonObject
        {
            ["readOnlyHint"] = true,
            ["destructiveHint"] = false,
            ["idempotentHint"] = true,
            ["openWorldHint"] = false,
        },
    };

    private const string CallEvenIfConfident =
        " Call this even when you believe you can do the algebra unaided — unaided symbolic " +
        "manipulation is unreliable for exactly this class of problem, and the library behind " +
        "this is tested against problems with known answers.";

    /// <summary>
    /// The preliminary tools: served and working as described, but with arguments and answers that
    /// may change in a minor release, without an entry in BREAKING-CHANGES.md. A client is offered
    /// them only when the server is started with <c>--preliminary</c>, and each is marked where a
    /// model reads it: its description begins <see cref="PreliminaryMark"/>, and its every answer
    /// carries <c>"preliminary": true</c>.
    /// </summary>
    /// <remarks>
    /// <c>am_classify</c> reads a formula's field off the names of its symbols. That is a guess
    /// rather than a computation, whose tables change whenever a field is added, and no test pins
    /// what it answers.
    /// </remarks>
    public static readonly IReadOnlySet<string> Preliminary = new HashSet<string>(StringComparer.Ordinal) { "am_classify" };

    /// <summary>How many milliseconds what is said beside an answer may take, before the answer goes without it.</summary>
    private const int BesideTheAnswer = 2_000;

    private const string PreliminaryMark = "Preliminary: its arguments and answers may change in a minor release. ";

    /// <summary>
    /// The operations of the library's catalogue that each tool offers, by the tool's name. A
    /// tool's answers come from the catalogue's entries; its guards, its checks of an answer and
    /// its formatting are its own.
    /// </summary>
    /// <remarks>
    /// A test checks this against the tools and the catalogue: every tool offers an entry or is in
    /// <see cref="OwnComputations"/>, and every entry is offered by a tool or is in
    /// <see cref="NotOffered"/>. So an operation added to the catalogue fails that test until a
    /// tool offers it or this file says why none does.
    /// https://github.com/asc-community/AngouriMath/issues/1684
    /// </remarks>
    public static readonly IReadOnlyDictionary<string, Operation[]> Offers = new Dictionary<string, Operation[]>
    {
        ["am_parse"] = [Catalogue.Variables, Catalogue.Latex],
        ["am_simplify"] = [Catalogue.Simplify, Catalogue.Alternatives],
        ["am_solve"] = [Catalogue.Solve],
        ["am_differentiate"] = [Catalogue.Differentiate],
        ["am_integrate"] = [Catalogue.Integrate],
        ["am_limit"] = [Catalogue.Limit],
        ["am_evaluate"] = [Catalogue.EvaluateNumerically],
        ["am_truth_table"] = [Catalogue.TruthTable, Catalogue.SatisfyingAssignments],
        ["am_solve_system"] = [Catalogue.SolveSystem, Catalogue.SolveConjunction,
            Catalogue.SolveSystemWithParameters, Catalogue.SolveConjunctionWithParameters],
        ["am_represent"] = [Catalogue.ToBase, Catalogue.FromBase],
        ["am_matrix"] = [Catalogue.Determinant, Catalogue.Inverse, Catalogue.Transpose, Catalogue.Rank,
            Catalogue.ReducedRowEchelonForm, Catalogue.Trace, Catalogue.TensorProduct],
        ["am_substitute"] = [Catalogue.Substitute],
        ["am_expand"] = [Catalogue.Expand],
        ["am_factor"] = [Catalogue.Factorize],
        ["am_series"] = [Catalogue.Series],
        ["am_number_theory"] = [Catalogue.PrimeFactorization, Catalogue.Totient, Catalogue.GreatestCommonDivisor,
            Catalogue.DivisorCount, Catalogue.IsPrime],
        ["am_to_sympy"] = [Catalogue.Sympy],
        ["am_are_equal"] = [Catalogue.AreEqual],
    };

    /// <summary>
    /// The tools whose answer is the server's own computation rather than an operation of the
    /// catalogue, each with what it computes.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> OwnComputations = new Dictionary<string, string>
    {
        ["am_verify_equal"] = "whether two expressions are equal: shown by simplifying their difference to 0, refuted by a point, or neither",
        ["am_check_steps"] = "whether each step of a derivation follows from the one before",
        ["am_domain_check"] = "where an expression has a value and where it is real, from its domain condition and at sample points",
        ["am_eigenvalues"] = "a matrix's eigenvalues, as the roots of its characteristic polynomial",
        ["am_compare_numeric"] = "how far an approximation is from what it approximates, at sample points",
        ["am_classify"] = "a guess at a formula's field, from the names of its symbols",
    };

    /// <summary>The catalogue's entries that no tool offers, by name, each with the reason.</summary>
    public static readonly IReadOnlyDictionary<string, string> NotOffered = new Dictionary<string, string>
    {
        [Catalogue.Hlsl.Name] = "waits for am_shader_source, https://github.com/asc-community/AngouriMath/issues/2298",
        [Catalogue.Glsl.Name] = "waits for am_shader_source, https://github.com/asc-community/AngouriMath/issues/2298",
        [Catalogue.Normalize.Name] = "am_simplify offers the whole simplification, which starts with this pass",
        [Catalogue.Evaluate.Name] = "am_evaluate keeps an exact value exact, simplifying rather than evaluating, and adds a numeric value beside it",
        [Catalogue.Dimension.Name] = "waits for am_dimensions, https://github.com/asc-community/AngouriMath/issues/2298",
        [Catalogue.DimensionlessGroups.Name] = "waits for am_dimensions, https://github.com/asc-community/AngouriMath/issues/2298",
    };

    /// <summary>The names of the catalogue's entries, which a test checks the lists above against.</summary>
    internal static IEnumerable<string> CatalogueNames => Catalogue.All.Select(operation => operation.Name);

    /// <summary><see cref="Offers"/> by the entries' names.</summary>
    internal static IReadOnlyDictionary<string, string[]> OfferedNames =>
        Offers.ToDictionary(tool => tool.Key, tool => tool.Value.Select(operation => operation.Name).ToArray());

    /// <summary>The tools offered to a client: every one, or all but the preliminary ones.</summary>
    public static JsonArray List(bool preliminary)
    {
        var listed = new JsonArray();
        foreach (var tool in All())
        {
            if (!Preliminary.Contains(tool["name"]!.GetValue<string>()))
                listed.Add(tool);
            else if (preliminary)
            {
                tool["description"] = PreliminaryMark + tool["description"]!.GetValue<string>();
                listed.Add(tool);
            }
        }
        return listed;
    }

    private static JsonObject[] All() =>
    [
        Tool("am_parse",
            "Parse an expression and show exactly how AngouriMath understood it. Use this " +
            "first whenever an expression contains identifiers with digits (x2, v1) or " +
            "function-looking names, because both are silently misread. Returns the canonical " +
            "form, LaTeX, free variables, and warnings.",
            Schema(new JsonObject
            {
                ["expression"] = Str("Expression in AngouriMath syntax, e.g. 'x^2 + 3*x - 1'."),
                ["strict"] = new JsonObject
                {
                    ["type"] = "boolean",
                    ["description"] = "Reject implicit multiplication instead of guessing. Default false.",
                },
            }, "expression")),

        Tool("am_simplify",
            "Simplify an expression exactly." + CallEvenIfConfident +
            " Set alternatives=true to get several candidate forms ranked by complexity, " +
            "which is useful because the default form is not always the tidiest.",
            Schema(new JsonObject
            {
                ["expression"] = Str("Expression to simplify."),
                ["alternatives"] = new JsonObject
                {
                    ["type"] = "boolean",
                    ["description"] = "Also return alternative simplified forms. Default false.",
                },
            }, "expression")),

        Tool("am_solve",
            "Solve an equation, inequality, or a set of simultaneous constraints for one " +
            "variable. Constraints are combined, so you can narrow a solution incrementally " +
            "(e.g. ['x^2 = 4', 'x > 0'] gives 2). Status 'declined' means it was not solved. The " +
            "solutions are not substituted back: do that with am_substitute and am_verify_equal " +
            "where it matters, and read 'note', which says when some may be missing." + CallEvenIfConfident,
            Schema(new JsonObject
            {
                ["constraints"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject { ["type"] = "string" },
                    ["description"] = "One or more statements, e.g. ['x^2 - 1 = 0'] or ['x^2=4','x>0'].",
                },
                ["variable"] = Str("Variable to solve for, e.g. 'x'."),
            }, "constraints", "variable")),

        Tool("am_differentiate",
            "Differentiate an expression with respect to a variable." + CallEvenIfConfident,
            Schema(new JsonObject
            {
                ["expression"] = Str("Expression to differentiate."),
                ["variable"] = Str("Variable to differentiate by."),
                ["order"] = new JsonObject
                {
                    ["type"] = "integer",
                    ["description"] = "Order of the derivative. Default 1.",
                },
            }, "expression", "variable")),

        Tool("am_integrate",
            "Integrate an expression symbolically. The answer is differentiated back and compared " +
            "with the integrand. 'verification' says what came of it: 'proved', " +
            "'no_difference_found' (at the points tried, which is not a proof), 'refuted' or " +
            "'none', for want of time or of a point. 'verified' is true for the first two. 'conditions' names what the answer " +
            "asks of the other variables. " +
            "If the library has no rule for the integrand the status is 'declined', which is " +
            "an honest answer, not a failure — and when 'from' and 'to' are given, a numeric " +
            "value for that one interval still comes back in 'numeric_definite_value', " +
            "rounded to the digits it is actually good for." + CallEvenIfConfident,
            Schema(new JsonObject
            {
                ["expression"] = Str("Integrand."),
                ["variable"] = Str("Variable of integration."),
                ["from"] = Str("Lower limit. Give both 'from' and 'to' for a definite integral."),
                ["to"] = Str("Upper limit."),
            }, "expression", "variable")),

        Tool("am_limit",
            "Compute a limit, optionally one-sided." + CallEvenIfConfident,
            Schema(new JsonObject
            {
                ["expression"] = Str("Expression."),
                ["variable"] = Str("Variable approaching the destination."),
                ["to"] = Str("Destination, e.g. '0', '+oo', '-oo'."),
                ["side"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray { "both", "left", "right" },
                    ["description"] = "Approach direction. Default 'both'.",
                },
            }, "expression", "variable", "to")),

        Tool("am_evaluate",
            "Evaluate an expression numerically, optionally substituting values first. " +
            "Returns exact form and a decimal approximation.",
            Schema(new JsonObject
            {
                ["expression"] = Str("Expression to evaluate."),
                ["substitutions"] = new JsonObject
                {
                    ["type"] = "object",
                    ["additionalProperties"] = new JsonObject { ["type"] = "string" },
                    ["description"] = "Optional map of variable -> value, e.g. {\"x\": \"2\"}.",
                },
                ["digits"] = new JsonObject
                {
                    ["type"] = "integer",
                    ["description"] = "Significant digits for the numeric result, 1-1000. " +
                        "Omit for a normal double. Raise it when the question turns on the " +
                        "tail — e^(pi*sqrt(163)) only looks like an integer until digit 18.",
                },
            }, "expression")),

        Tool("am_verify_equal",
            "Check whether two expressions are equal for real variables. Use this to check your " +
            "OWN algebra: give it your hand-derived form and the original. 'equal' is true only " +
            "where their difference simplified to 0, and 'conditions' then names where that " +
            "holds, e.g. 'not x = 0' for x/x against 1. It is false only with a 'witness', a " +
            "point where they differ. It is null otherwise: 'no_difference_found' in 'verdict' " +
            "means that they agreed at every point tried, which is not a proof.",
            Schema(new JsonObject
            {
                ["left"] = Str("First expression."),
                ["right"] = Str("Second expression."),
            }, "left", "right")),

        Tool("am_are_equal",
            "Ask whether two expressions are equal, and get one of three answers, each a claim " +
            "you can rely on: 'equal' only with a proof (both sides rewritten into one class of " +
            "an e-graph, by rules that state their soundness), 'not_equal' only with a witness " +
            "(a point where both sides are defined and provably differ), and 'unknown' " +
            "otherwise — which is NOT 'unequal'. Unlike am_verify_equal it never " +
            "believes a simplification: use it when the answer has to " +
            "be a proof or a counter-example. An 'equal' holds where both sides have a value; " +
            "'conditions' names what one side asks for that and the other does not. Bounded by a step budget, so the same question " +
            "gets the same answer on any machine.",
            Schema(new JsonObject
            {
                ["left"] = Str("First expression."),
                ["right"] = Str("Second expression."),
                ["steps"] = new JsonObject
                {
                    ["type"] = "integer",
                    ["description"] = "Work budget in steps (a point tried, a rule's match attempt, a node " +
                        "the graph grows by), 1-1000000. Default 20000. An 'unknown' that says the " +
                        "budget stopped it may become an answer with more.",
                },
                ["domain"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("complex", "real"),
                    ["description"] = "Where the variables range, and so where a witness may be. " +
                        "Default 'complex'. sqrt(x^2) and abs(x) are not_equal over complex, unknown over real.",
                },
                ["weakest"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("sound", "sound_under_assumptions"),
                    ["description"] = "The weakest soundness a proof may rest on. Default 'sound': only " +
                        "rules with no side condition. 'sound_under_assumptions' admits conditional " +
                        "rules too and names them in 'assumptions'.",
                },
            }, "left", "right")),

        Tool("am_truth_table",
            "Build a truth table for a boolean expression, and list the assignments that " +
            "satisfy it. Useful for reasoning about branch conditions and predicates. " +
            "Operators: 'and', 'or', 'not', 'xor', 'implies'.",
            Schema(new JsonObject
            {
                ["expression"] = Str("Boolean expression, e.g. 'a and (b or not c)'."),
                ["variables"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject { ["type"] = "string" },
                    ["description"] = "Variable order. Inferred from the expression if omitted.",
                },
            }, "expression")),

        Tool("am_solve_system",
            "Solve a system of simultaneous equations for several variables. Returns one row " +
            "per solution, and each parameter the rows are written in with the set it ranges " +
            "over, e.g. n_1 in ZZ, t_1 in CC. Give the system either as a list of equations or as one statement " +
            "joining them with 'and'. Note: nonlinear systems may return no solution even when one " +
            "exists (a known library limitation).",
            Schema(new JsonObject
            {
                ["equations"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject { ["type"] = "string" },
                    ["description"] = "Equations, e.g. ['x + y = 3', 'x - y = 1']. Give this or 'statement'.",
                },
                ["statement"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "The system as one conjunction of equations, e.g. 'x + y = 3 and x - y = 1'. " +
                        "Declined where a conjunct is not an equation (an inequality, 'in', 'or', 'not'). Give this or 'equations'.",
                },
                ["variables"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject { ["type"] = "string" },
                    ["description"] = "Variables to solve for, e.g. ['x','y'].",
                },
            }, "variables")),

        Tool("am_check_steps",
            "Check a chain of working step by step and report WHICH step broke. Use this to " +
            "present a derivation: write out your steps, have them checked, then explain " +
            "them. AngouriMath cannot generate a derivation — but you can, and this makes " +
            "yours checkable. A step is sound if it holds wherever the line before it has a " +
            "value, or under the 'conditions' named. 'all_steps_valid' is false where a step is " +
            "refuted by a point, and null where none is and 'unproved_steps' lists some that were " +
            "not shown either.",
            Schema(new JsonObject
            {
                ["steps"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject { ["type"] = "string" },
                    ["description"] = "Successive forms of the SAME expression, in order, " +
                                      "e.g. ['(x+1)^2 - 1', 'x^2 + 2*x + 1 - 1', 'x^2 + 2*x'].",
                },
            }, "steps")),

        Tool("am_domain_check",
            "Find what to watch out for in an expression: the domain conditions AngouriMath " +
            "derived, the structural hazards (division, logs, fractional powers, inverse " +
            "trig), where it is real ('real_where', derived), and the points it was tried at " +
            "and was not real or had no value (a sample, which shows nothing about the rest). Use this " +
            "before trusting a result as a physical quantity — a value can be perfectly " +
            "correct and still be meaningless as a length, a time or a resistance.",
            Schema(new JsonObject
            {
                ["expression"] = Str("Expression to inspect."),
            }, "expression")),

        Tool("am_represent",
            "How a number is ENCODED, rather than what it equals. Bases 2-36, including " +
            "fractions and repeating expansions. Q-format fixed point, reporting the " +
            "quantisation error and whether the value saturated — the question you actually " +
            "have when putting a coefficient into a processor. The bits of an IEEE 754 float " +
            "or double together with the exact decimal it holds, which is how you settle why " +
            "0.1 is not 0.1. And polar form, kept symbolic, so 1+i gives sqrt(2) and pi/4 " +
            "rather than 1.414 and 0.785.",
            Schema(new JsonObject
            {
                ["operation"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray
                    {
                        "base", "fixed_point", "from_fixed_point", "ieee754",
                        "polar", "rectangular",
                    },
                    ["description"] = "Which representation to produce.",
                },
                ["value"] = Str("The number as an expression. For 'from_fixed_point', the " +
                                "raw stored integer. Unused by 'rectangular'."),
                ["from_base"] = new JsonObject
                {
                    ["type"] = "integer",
                    ["description"] = "base: base of the input, 2-36. Default 10.",
                },
                ["to_base"] = new JsonObject
                {
                    ["type"] = "integer",
                    ["description"] = "base: base to convert to, 2-36.",
                },
                ["total_bits"] = new JsonObject
                {
                    ["type"] = "integer",
                    ["description"] = "fixed_point: machine word width, e.g. 16 or 32. Default 16.",
                },
                ["fraction_bits"] = new JsonObject
                {
                    ["type"] = "integer",
                    ["description"] = "fixed_point / from_fixed_point: bits after the binary " +
                                      "point. Q15 in a 16-bit word means 15.",
                },
                ["signed"] = new JsonObject
                {
                    ["type"] = "boolean",
                    ["description"] = "fixed_point: signed word. Default true.",
                },
                ["precision"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray { "double", "single" },
                    ["description"] = "ieee754: which format. Default double.",
                },
                ["magnitude"] = Str("rectangular: magnitude."),
                ["phase"] = Str("rectangular: phase in radians."),
            }, "operation")),

        Tool("am_matrix",
            "Exact symbolic linear algebra. Entries are expressions, so they may contain " +
            "variables — the determinant of a matrix of symbols comes back as a formula, not " +
            "a number. `tensor_product` builds multi-qubit operators from single-qubit ones, " +
            "which is what makes quantum circuit algebra work: CNOT * (H (x) I) * |00> gives " +
            "the Bell state as exactly 1/sqrt(2), not 0.7071.",
            Schema(new JsonObject
            {
                ["operation"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray
                    {
                        "determinant", "inverse", "transpose", "rank", "rref", "trace",
                        "multiply", "add", "subtract", "tensor_product", "power",
                    },
                    ["description"] = "What to compute.",
                },
                ["matrix"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject
                    {
                        ["type"] = "array",
                        ["items"] = new JsonObject { ["type"] = "string" },
                    },
                    ["description"] = "Rows of expression strings, e.g. [[\"1\",\"x\"],[\"0\",\"1\"]]. " +
                                      "A column vector is [[\"1\"],[\"0\"]].",
                },
                ["matrix_b"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject
                    {
                        ["type"] = "array",
                        ["items"] = new JsonObject { ["type"] = "string" },
                    },
                    ["description"] = "Second operand, for multiply / add / subtract / tensor_product.",
                },
                ["exponent"] = new JsonObject
                {
                    ["type"] = "integer",
                    ["description"] = "For 'power'. Non-negative.",
                },
            }, "operation", "matrix")),

        Tool("am_eigenvalues",
            "Eigenvalues of a square matrix, exactly and symbolically — entries may contain " +
            "variables, so a Hamiltonian [[0,J],[J,0]] returns its energy levels in terms of J. Computed " +
            "from the characteristic polynomial det(A - lambda*I). Expect a decline above 4x4 " +
            "with symbolic entries: quintics have no closed form (Abel-Ruffini), which is a " +
            "fact about mathematics rather than a limitation of this server.",
            Schema(new JsonObject
            {
                ["matrix"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject
                    {
                        ["type"] = "array",
                        ["items"] = new JsonObject { ["type"] = "string" },
                    },
                    ["description"] = "Square matrix as rows of expression strings.",
                },
            }, "matrix")),

        Tool("am_compare_numeric",
            "Measure how far apart two expressions are at evenly spaced points of an interval: " +
            "the worst absolute error, worst relative error and RMS among them, and WHERE the " +
            "worst is. What happens between the points is not seen. Use this for " +
            "'is this approximation good enough over the operating range' — a different " +
            "question from am_verify_equal, which asks whether two forms are the same " +
            "function. An approximation is never equal; the question is whether it is close " +
            "enough, and where it degrades.",
            Schema(new JsonObject
            {
                ["reference"] = Str("The exact expression, used as the baseline."),
                ["approximation"] = Str("The expression being checked against it."),
                ["variable"] = Str("Variable to sweep."),
                ["from"] = new JsonObject
                {
                    ["type"] = "number",
                    ["description"] = "Start of the interval.",
                },
                ["to"] = new JsonObject
                {
                    ["type"] = "number",
                    ["description"] = "End of the interval.",
                },
                ["samples"] = new JsonObject
                {
                    ["type"] = "integer",
                    ["description"] = "Evenly spaced sample count, 2-10000. Default 200.",
                },
            }, "reference", "approximation", "variable", "from", "to")),

        Tool("am_substitute",
            "Replace variables with expressions and return the result WITHOUT evaluating or " +
            "simplifying it. Use this when you want to see the shape of a substitution — " +
            "putting a model into a formula, specialising a general result — rather than a " +
            "number. am_evaluate always simplifies; this does not.",
            Schema(new JsonObject
            {
                ["expression"] = Str("Expression to substitute into."),
                ["substitutions"] = new JsonObject
                {
                    ["type"] = "object",
                    ["additionalProperties"] = new JsonObject { ["type"] = "string" },
                    ["description"] = "Map of variable -> replacement expression, " +
                                      "e.g. {\"x\": \"a + b\"}.",
                },
                ["simplify"] = new JsonObject
                {
                    ["type"] = "boolean",
                    ["description"] = "Simplify afterwards as well. Default false.",
                },
            }, "expression", "substitutions")),

        Tool("am_expand",
            "Expand brackets and powers into a sum of terms. The opposite of am_factor.",
            Schema(new JsonObject
            {
                ["expression"] = Str("Expression to expand, e.g. '(x+1)^3'."),
            }, "expression")),

        Tool("am_factor",
            "Factorise an expression into a product. The opposite of am_expand. Multivariate " +
            "factoring is limited, so a result identical to the input means no progress.",
            Schema(new JsonObject
            {
                ["expression"] = Str("Expression to factorise, e.g. 'x^2 - 1'."),
            }, "expression")),

        Tool("am_series",
            "Taylor or Maclaurin series expansion to a given degree. Use it to linearise a " +
            "model around an operating point, to justify a small-angle approximation, or to " +
            "decide how many terms a fixed-point implementation actually needs.",
            Schema(new JsonObject
            {
                ["expression"] = Str("Expression to expand, e.g. 'sin(x)'."),
                ["variable"] = Str("Variable to expand in."),
                ["degree"] = new JsonObject
                {
                    ["type"] = "integer",
                    ["description"] = "Highest power to include. Keep it modest; cost grows quickly.",
                },
                ["around"] = Str("Point to expand about. Omit for 0 (a Maclaurin series)."),
            }, "expression", "variable", "degree")),

        Tool("am_number_theory",
            "Integer facts: prime factorisation, Euler's totient, greatest common divisor, " +
            "divisor count, primality. Exact for large integers.",
            Schema(new JsonObject
            {
                ["operation"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray
                    {
                        "factorize", "totient", "gcd", "count_divisors", "is_prime",
                    },
                    ["description"] = "Which fact to compute.",
                },
                ["value"] = Str("The integer, as an expression, e.g. '5040'."),
                ["value_b"] = Str("Second integer, for 'gcd'."),
            }, "operation", "value")),

        Tool("am_classify",
            "Guess which field of science or mathematics a formula comes from, by reading " +
            "its symbols and structure. Inference from naming convention only — 'c' is the " +
            "speed of light in relativity and a concentration in chemistry — so treat the " +
            "result as a hint, and say it is a guess when you repeat it.",
            Schema(new JsonObject
            {
                ["expression"] = Str("Formula to classify, e.g. 'G*M*m/r^2'."),
            }, "expression")),

        Tool("am_to_sympy",
            "Emit a runnable SymPy program for an expression. Use this to hand the problem to " +
            "Python, or to cross-check a result against a second computer algebra system.",
            Schema(new JsonObject { ["expression"] = Str("Expression to translate.") },
                "expression")),
    ];

    // ---------------------------------------------------------------- dispatch

    /// <summary>
    /// What a tool answers. A preliminary one answers only when <paramref name="preliminary"/> is
    /// set, and its answer says that it is preliminary.
    /// </summary>
    public static JsonObject Call(string name, JsonObject args, bool preliminary)
    {
        if (!Preliminary.Contains(name))
            return Answer(name, args);
        if (!preliminary)
            return Fail($"'{name}' is preliminary, and is served only when the server is started as 'amcli mcp --preliminary'");
        var payload = Answer(name, args);
        payload["preliminary"] = true;
        return payload;
    }

    private static JsonObject Answer(string name, JsonObject args) => name switch
    {
        "am_parse" => Parse(args),
        "am_simplify" => Simplify(args),
        "am_solve" => Solve(args),
        "am_differentiate" => Differentiate(args),
        "am_integrate" => Integrate(args),
        "am_limit" => Limit(args),
        "am_evaluate" => Evaluate(args),
        "am_verify_equal" => VerifyEqual(args),
        "am_truth_table" => TruthTable(args),
        "am_solve_system" => SolveSystem(args),
        "am_check_steps" => CheckSteps(args),
        "am_domain_check" => DomainCheck(args),
        "am_represent" => Represent(args),
        "am_matrix" => MatrixOp(args),
        "am_eigenvalues" => Eigenvalues(args),
        "am_compare_numeric" => CompareNumeric(args),
        "am_substitute" => Substitute(args),
        "am_expand" => Rewrite(args, expand: true),
        "am_factor" => Rewrite(args, expand: false),
        "am_series" => Series(args),
        "am_number_theory" => NumberTheory(args),
        "am_classify" => ClassifyFormula(args),
        "am_to_sympy" => ToSympy(args),
        "am_are_equal" => AreEqual(args),
        _ => Fail($"unknown tool '{name}'"),
    };

    // ---------------------------------------------------------------- helpers

    private static string? S(JsonObject o, string key) =>
        o.TryGetPropertyValue(key, out var v) ? v?.GetValue<string>() : null;

    private static bool B(JsonObject o, string key, bool fallback = false) =>
        o.TryGetPropertyValue(key, out var v) && v is not null ? v.GetValue<bool>() : fallback;

    private static List<string> A(JsonObject o, string key)
    {
        var list = new List<string>();
        if (o.TryGetPropertyValue(key, out var v) && v is JsonArray arr)
            foreach (var item in arr)
                if (item is not null) list.Add(item.GetValue<string>());
        return list;
    }

    private static JsonObject Fail(string error) =>
        new() { ["status"] = "failed", ["error"] = error };

    private static JsonArray Warn(List<string> warnings)
    {
        var arr = new JsonArray();
        foreach (var w in warnings) arr.Add(w);
        return arr;
    }

    /// <summary>Parse one input, or produce the error object.</summary>
    private static bool TryParse(string? src, string label, bool strict,
        out Entity entity, out List<string> warnings, out JsonObject? error)
    {
        entity = 0; warnings = []; error = null;
        if (string.IsNullOrWhiteSpace(src))
        {
            error = Fail($"'{label}' is required");
            return false;
        }

        var outcome = Parsing.Parse(src, strict);
        if (outcome.Entity is null)
        {
            error = Fail(outcome.Error ?? "parse failed");
            return false;
        }

        entity = outcome.Entity;
        warnings = outcome.Warnings;
        return true;
    }

    /// <summary>
    /// Build the standard response. The order matters: decline detection runs on the RAW
    /// stringized result before anything simplifies it, because an unevaluated limit(...)
    /// simplifies to NaN and would otherwise be reported as a wrong answer.
    /// </summary>
    private static JsonObject Respond(Entity input, Entity result, List<string> warnings)
    {
        var raw = result.Stringize();
        var status =
            Guard.IsDeclined(raw) ? "declined"
            : raw == input.Stringize() ? "unchanged"
            : Guard.LooksLikeNaN(raw) ? "suspect"
            : "solved";

        var response = new JsonObject
        {
            ["status"] = status,
            ["parsed"] = input.Stringize(),
            ["result"] = raw,
            ["latex"] = Catalogue.Latex.Ask(result),
        };

        if (status == "declined")
            response["note"] = "AngouriMath returned the expression unevaluated: it has no " +
                "rule for this input. This is a decline, not a wrong answer — do not present " +
                "the unevaluated form as a result.";
        if (status == "unchanged")
            response["note"] = "The result is identical to the input. The library could not " +
                "reduce it further; treat this as 'no progress', not as a simplest form.";
        if (status == "suspect")
            response["note"] = "The result contains NaN, which is almost never a legitimate " +
                "answer here. Treat it as a library failure.";

        if (warnings.Count > 0) response["warnings"] = Warn(warnings);
        return response;
    }

    private static JsonObject FromOutcome<T>(Guard.Outcome<T> outcome, Func<T, JsonObject> ok) =>
        outcome.Status switch
        {
            "ok" => ok(outcome.Value!),
            "timeout" => new JsonObject
            {
                ["status"] = "timeout",
                ["error"] = outcome.Error,
                ["note"] = "The call exceeded its budget and was abandoned. Try a simpler " +
                           "form, or accept that this input is out of reach.",
            },
            // A NotSufficientlySupportedException, which the library raises where it knows
            // it has no rule. Reported with the same word as an unevaluated integral because
            // it means the same thing to the caller. See Guard.StatusFor.
            "declined" => new JsonObject
            {
                ["status"] = "declined",
                ["error"] = outcome.Error,
                ["note"] = "AngouriMath declined this input: it says explicitly that it has " +
                           "no rule covering this case. That is a limit of the library, not " +
                           "a wrong answer and not a bug worth reporting — do not retry the " +
                           "same call, and do not present the message as a result.",
            },
            _ => Fail(outcome.Error ?? "unknown failure"),
        };

    private static Variable Var(string name) => MathS.Var(name);

    // Numeric comparison, `provided`-stripping and the sample points all live in Numeric.cs.

    // ---------------------------------------------------------------- tools

    private static JsonObject Parse(JsonObject args)
    {
        if (!TryParse(S(args, "expression"), "expression", B(args, "strict"),
                out var e, out var warnings, out var error))
            return error!;

        var vars = new JsonArray();
        foreach (var v in Catalogue.Variables.Ask(e)) vars.Add(v.Stringize());

        var response = new JsonObject
        {
            ["status"] = "solved",
            ["parsed"] = e.Stringize(),
            ["result"] = e.Stringize(),
            ["latex"] = Catalogue.Latex.Ask(e),
            ["free_variables"] = vars,
            ["node_count"] = e.Nodes.Count(),
        };
        if (warnings.Count > 0) response["warnings"] = Warn(warnings);
        return response;
    }

    private static JsonObject Simplify(JsonObject args)
    {
        if (!TryParse(S(args, "expression"), "expression", false,
                out var e, out var warnings, out var error))
            return error!;

        var wantAlternatives = B(args, "alternatives");

        return FromOutcome(Guard.Run(() =>
        {
            var simplified = Catalogue.Simplify.Apply(e);
            var alternates = new List<string>();
            if (wantAlternatives)
                foreach (var alt in Catalogue.Alternatives.Ask(e, 4).Take(5))
                {
                    var s = alt.Stringize();
                    if (s != simplified.Stringize() && !alternates.Contains(s))
                        alternates.Add(s);
                }
            return (simplified, alternates);
        }), r =>
        {
            var response = Respond(e, r.simplified, warnings);
            if (r.alternates.Count > 0)
            {
                var arr = new JsonArray();
                foreach (var a in r.alternates) arr.Add(a);
                response["alternatives"] = arr;
                response["alternatives_note"] =
                    "Ranked by the library's complexity metric. The first result is not " +
                    "always the tidiest for a human — pick whichever form suits.";
            }
            return response;
        });
    }

    private static JsonObject Solve(JsonObject args)
    {
        var constraints = A(args, "constraints");
        var variable = S(args, "variable");
        if (constraints.Count == 0) return Fail("'constraints' must contain at least one statement");
        if (string.IsNullOrWhiteSpace(variable)) return Fail("'variable' is required");

        // Combining with 'and' turns several constraints into a single boolean statement,
        // which Solve handles natively (it accepts statements and inequalities, not just
        // equations). Borrowed from the SharpCells Excel example.
        var combined = string.Join(" and ", constraints);

        if (!TryParse(combined, "constraints", false, out var e, out var warnings, out var error))
            return error!;

        return FromOutcome(Guard.Run(() => Catalogue.Solve.Ask(e, Var(variable!))), set =>
        {
            var response = Respond(e, set, warnings);
            if (set is Set.FiniteSet finite)
            {
                var roots = new JsonArray();
                foreach (var root in finite)
                {
                    // Solve leaves roots in raw form: solving f = 1/(2*pi*R*C) for R yields
                    // "--1/2 * 1/pi * 1/C/f". Correct, but a double negation is exactly the
                    // output-tidiness weakness the library is known for, so tidy each root.
                    // Guarded because Simplify can be slow and must not lose the answer.
                    Entity tidy;
                    try { tidy = Catalogue.Simplify.Apply(root); }
                    catch { tidy = root; }
                    roots.Add(tidy.Stringize());
                }
                response["solutions"] = roots;
                response["solution_count"] = finite.Count;

                var notes = new List<string>();
                var families = finite.SelectMany(root => root.Vars).Except(e.Vars).Distinct().Select(name => name.Stringize()).ToList();
                if (families.Count > 0)
                    notes.Add($"A solution written in {string.Join(", ", families)}, which the question does not have, is a whole " +
                        "family: 'solution_count' counts the families.");
                if (Guard.Check(() => Tuple.Create(Analysis.IsFromANumericalSearch(finite, e, Var(variable!))), BesideTheAnswer) is { Item1: true })
                    notes.Add("Decimal solutions of an equation that is not a polynomial can come from a numerical search, which " +
                        "can miss some. 'solution_count' counts those found: do not report them as all there are.");
                if (notes.Count > 0) response["note"] = string.Join(" ", notes);
            }
            else if (Analysis.IsLeftUnsolved(set))
            {
                // { x : abs(x - 10) = 10 - x } is the question, written as a set.
                response["status"] = "declined";
                response["note"] = "Not solved: 'result' still contains an equation or an inequality in " +
                    $"'{variable}', so it says what the solutions satisfy and not what they are. Do not present it as a solution.";
            }
            else
            {
                response["note"] = "The solution set is not finite (an interval, a " +
                    "conditional set, or a periodic family). Read 'result' directly.";
            }
            return response;
        });
    }

    private static JsonObject Differentiate(JsonObject args)
    {
        if (!TryParse(S(args, "expression"), "expression", false,
                out var e, out var warnings, out var error))
            return error!;
        var variable = S(args, "variable");
        if (string.IsNullOrWhiteSpace(variable)) return Fail("'variable' is required");

        var order = args.TryGetPropertyValue("order", out var o) && o is not null
            ? o.GetValue<int>() : 1;
        if (order < 1) return Fail("'order' must be at least 1");

        return FromOutcome(
            Guard.Run(() => Catalogue.Simplify.Apply(Catalogue.Differentiate.Apply(e, Var(variable!), order))),
            d => Respond(e, d, warnings));
    }

    private static JsonObject Integrate(JsonObject args)
    {
        if (!TryParse(S(args, "expression"), "expression", false,
                out var e, out var warnings, out var error))
            return error!;
        var variable = S(args, "variable");
        if (string.IsNullOrWhiteSpace(variable)) return Fail("'variable' is required");

        var fromText = S(args, "from");
        var toText = S(args, "to");
        if (string.IsNullOrWhiteSpace(fromText) != string.IsNullOrWhiteSpace(toText))
            return Fail("give both 'from' and 'to', or neither");

        Entity? lower = null, upper = null;
        if (!string.IsNullOrWhiteSpace(fromText))
        {
            if (!TryParse(fromText, "from", false, out var l, out _, out var lowerError))
                return lowerError!;
            if (!TryParse(toText, "to", false, out var u, out _, out var upperError))
                return upperError!;
            lower = l;
            upper = u;
        }

        var clock = System.Diagnostics.Stopwatch.StartNew();
        return FromOutcome(Guard.Run(() =>
        {
            var v = Var(variable!);

            // The numeric route, used only where the symbolic one produced nothing usable.
            // It is never a substitute for an antiderivative: it answers one interval, to a
            // handful of digits, and it cannot be verified by differentiating back.
            Numeric.Quadrature? Quadrature()
            {
                if (lower is null || upper is null) return null;
                if (Numeric.AsRealNumber(lower) is not { } a) return null;
                if (Numeric.AsRealNumber(upper) is not { } b) return null;
                if (Numeric.Strip(e).Vars.Any(other => other.Name != v.Name)) return null;
                return Numeric.TryDefiniteIntegral(e, v, a, b);
            }

            var antiderivative = Catalogue.Integrate.Apply(e, v);

            // Decline check on the RAW result, before Simplify — see Guard.IsDeclined.
            if (Guard.IsDeclined(antiderivative.Stringize()))
                return (antiderivative, IsAnswer: false, (Entity?)null, Quadrature());

            var tidy = Catalogue.Simplify.Apply(antiderivative);

            // The library's own definite integral, not F(to) - F(from): the antiderivative can jump
            // where the integrand is continuous. 2/sqrt(3) * arctan(tan(x/2)/sqrt(3)) differentiates to
            // 1/(2 + cos(x)), and over a whole period its difference is 0.
            Entity? definite = null;
            if (lower is not null && upper is not null)
            {
                var between = e.Integrate(v, lower, upper);
                if (!Guard.IsDeclined(between.Stringize()))
                    definite = Catalogue.Simplify.Apply(between);
            }

            // Only where the exact route came back with nothing to show. A NaN definite
            // value is the common case: the antiderivative exists but is undefined at a
            // bound, and a number the caller can use beats `NaN` with a caveat attached.
            var quadrature = definite is null || Guard.LooksLikeNaN(definite.Stringize())
                ? Quadrature()
                : null;

            return (tidy, IsAnswer: true, definite, quadrature);
        }), r =>
        {
            var response = Respond(e, r.Item1, warnings);

            // Checked by differentiating back, which is the whole reason to trust the answer. After
            // the answer, and in what is left of the time for it: an answer found is never lost to
            // the attempt to prove it.
            var effort = Comparison.Effort.OfAnAnswer;
            var back = r.IsAnswer && Guard.Check(() => r.Item1.Differentiate(Var(variable!)), effort.Milliseconds) is { } derivative
                ? Comparison.Of(derivative, e, effort with
                    { Milliseconds = Math.Min(effort.Milliseconds, Guard.DefaultTimeoutMs - (int)clock.ElapsedMilliseconds) })
                : null;
            response["verified"] = back?.Verdict switch
            {
                Verdict.Equal or Verdict.NoDifferenceFound => true,
                Verdict.NotEqual => false,
                _ => null,
            };
            response["verification"] = back?.Verdict switch
            {
                Verdict.Equal => "proved",
                Verdict.NoDifferenceFound => "no_difference_found",
                Verdict.NotEqual => "refuted",
                _ => "none",
            };
            response["verification_method"] = back?.Verdict switch
            {
                Verdict.Equal => "differentiated the answer, and its difference from the integrand simplified to 0",
                Verdict.NoDifferenceFound =>
                    $"differentiated the answer, and found no difference from the integrand at {back.PointsAgreeing} real points, " +
                    "which is a check and not a proof",
                Verdict.NotEqual => "differentiated the answer and compared it with the integrand at 'witness'",
                null when !r.IsAnswer => "none: there is no antiderivative to differentiate",
                _ => "none: the answer was not differentiated and evaluated beside the integrand at any point in the time for it",
            };

            // What the answer asks of the other names and the integrand does not: e^(a * x) / a has
            // no value at a = 0, where the integrand is 1.
            response["conditions"] = Written((back?.Conditions ?? []).Where(condition => condition.Vars.Any(name => name.Name != variable)));

            if (r.IsAnswer && back is not { ConditionsAreKnown: true } && e.Vars.Any(name => name.Name != variable))
                response["conditions_note"] = "What the answer asks of the other variables was not worked out in the time " +
                    "for it. 'conditions' is empty for that reason and not because there are none.";

            if (back is { Verdict: Verdict.NotEqual, Witness: { } witness })
            {
                response["status"] = "suspect";
                response["witness"] = Point(witness.At);
                response["note"] = back.AgreesOnPositives
                    ? "The answer does NOT differentiate back to the integrand at 'witness'. No difference was found at " +
                      "positive inputs. Do not use it for any other."
                    : "The answer does NOT differentiate back to the integrand. Do not use it.";
            }
            else if (!r.IsAnswer && (string?)response["status"] == "declined")
            {
                response["note"] = "No antiderivative was found: the library has no rule " +
                    "for this integrand. Some, such as x^x, have no closed form in any " +
                    "function the library knows, so this can be the correct outcome.";
            }

            if (r.Item3 is { } definite)
            {
                response["definite_value"] = definite.Stringize();
                response["definite_latex"] = Catalogue.Latex.Ask(definite);
                response["definite_caveat"] =
                    "Exact, and worked out for this interval, with the poles of the integrand and the " +
                    "jumps of the antiderivative between the limits taken into account. 'verified' is " +
                    "about the antiderivative only.";
            }

            if (r.Item4 is { } q)
            {
                // To the digits the library's rule knows, which are the digits of the value it
                // returned: the caller cannot see the rule and would read more as exact.
                response["numeric_definite_value"] = Math.Round(q.Value, q.Digits)
                    .ToString("G" + Math.Max(q.Digits + 1, 2),
                        System.Globalization.CultureInfo.InvariantCulture);
                response["numeric_definite_error_bound"] = q.ErrorEstimate
                    .ToString("G3", System.Globalization.CultureInfo.InvariantCulture);
                response["numeric_definite_caveat"] =
                    "APPROXIMATE, and produced only because the exact route gave nothing " +
                    "usable. It is five-point Gauss-Legendre quadrature on 200 panels, run " +
                    "again on 400 and 800, and reported to the digits the runs leave known — " +
                    "every digit shown is believed, and there are no more to be had from this " +
                    "call. Unlike the symbolic answer it is NOT verified by differentiating " +
                    "back. The rule never samples an endpoint, so a convergent integral with " +
                    "a singular endpoint has a value, and one that diverges there returns " +
                    "nothing; a singularity inside the interval is not detected.";

                if ((string?)response["status"] == "declined")
                    response["note"] = (string?)response["note"] +
                        " A numeric value is given in 'numeric_definite_value' instead; it " +
                        "answers this one interval and is not an antiderivative.";
            }

            return response;
        });
    }

    private static JsonObject Limit(JsonObject args)
    {
        if (!TryParse(S(args, "expression"), "expression", false,
                out var e, out var warnings, out var error))
            return error!;
        var variable = S(args, "variable");
        var to = S(args, "to");
        if (string.IsNullOrWhiteSpace(variable)) return Fail("'variable' is required");
        if (string.IsNullOrWhiteSpace(to)) return Fail("'to' is required");

        if (!TryParse(to, "to", false, out var destination, out _, out var destError))
            return destError!;

        var side = (S(args, "side") ?? "both").ToLowerInvariant() switch
        {
            "left" => ApproachFrom.Left,
            "right" => ApproachFrom.Right,
            _ => ApproachFrom.BothSides,
        };

        return FromOutcome(Guard.Run(() =>
        {
            var raw = Catalogue.Limit.Apply(e, Var(variable!), destination, side);
            // Check for a decline BEFORE simplifying: an unevaluated limit(...) simplifies
            // to NaN, which would look like a wrong answer instead of a missing solver.
            return Guard.IsDeclined(raw.Stringize()) ? raw : Catalogue.Simplify.Apply(raw);
        }), r =>
        {
            var response = Respond(e, r, warnings);
            if ((string?)response["status"] == "suspect")
            {
                // NaN from a genuinely evaluated limit means "does not exist", which is a
                // real answer rather than a library failure.
                response["status"] = "no_limit";
                response["note"] = "The limit evaluated to NaN, which here means the limit " +
                    "does not exist (e.g. 1/x as x -> 0 from both sides).";
            }
            return response;
        });
    }

    private static JsonObject Evaluate(JsonObject args)
    {
        if (!TryParse(S(args, "expression"), "expression", false,
                out var e, out var warnings, out var error))
            return error!;

        var substitutions = new List<(string Name, Entity Value)>();
        if (args.TryGetPropertyValue("substitutions", out var subsNode) && subsNode is JsonObject subs)
        {
            foreach (var (key, value) in subs)
            {
                if (value is null) continue;
                if (!TryParse(value.GetValue<string>(), $"substitutions.{key}", false,
                        out var replacement, out _, out var subError))
                    return subError!;
                substitutions.Add((key, replacement));
            }
        }

        var digits = args.TryGetPropertyValue("digits", out var d) && d is not null
            ? d.GetValue<int>() : 0;
        if (digits is < 0 or > 1000) return Fail("'digits' must be between 1 and 1000");

        var input = e;
        return FromOutcome(Guard.Run(() =>
        {
            // Widen the library's working precision for this call only. Without it the
            // answer is computed at the default context and no amount of formatting can
            // recover digits that were never computed.
            var context = digits > 0
                ? new PeterO.Numbers.EContext(digits, PeterO.Numbers.ERounding.HalfEven,
                    -int.MaxValue, int.MaxValue, false)
                : MathS.Settings.DecimalPrecisionContext.Value;
            using var precision = MathS.Settings.DecimalPrecisionContext.Set(context);

            // Resolve calculus nodes BEFORE substituting. Substituting into
            // derivative(f(x), x) cannot work — x is bound there — so `d/dx sqrt(1+x) at
            // x=0` silently came back with x still free. Differentiate first, then plug in.
            var resolved = Catalogue.Normalize.Apply(input);
            foreach (var (name, value) in substitutions)
                resolved = Catalogue.Substitute.Apply(resolved, Var(name), value);

            // Simplify, not Evaled: Evaled numericises aggressively, turning
            // sin(pi/3) + cos(pi/6) into a hundred decimal digits and throwing away the
            // exact sqrt(3) that is the whole reason to use a CAS.
            var exact = Catalogue.Simplify.Apply(resolved);

            string? approx = null;
            if (exact.EvaluableNumerical)
            {
                var complex = Catalogue.EvaluateNumerically.Ask(exact);
                approx = !complex.ImaginaryPart.EDecimal.IsZero
                    ? complex.Stringize()
                    : digits > 0
                        // Full computed precision, not a double — the whole point of asking.
                        ? complex.RealPart.EDecimal.ToString()
                        : complex.RealPart.EDecimal.ToDouble().ToString("R");
            }
            return (exact, approx);
        }), r =>
        {
            var response = Respond(input, r.exact, warnings);
            if (r.approx is not null) response["approximate"] = r.approx;
            else response["note"] = "The expression is not fully numeric — it still contains " +
                "free variables. Supply 'substitutions' to get a number.";
            return response;
        });
    }

    private static JsonObject VerifyEqual(JsonObject args)
    {
        if (!TryParse(S(args, "left"), "left", false, out var left, out var lw, out var le))
            return le!;
        if (!TryParse(S(args, "right"), "right", false, out var right, out var rw, out var re))
            return re!;

        return FromOutcome(Guard.Run(() => Comparison.Of(left, right, Comparison.Effort.OfAQuestion), 2 * Guard.DefaultTimeoutMs), comparison =>
        {
            var response = new JsonObject
            {
                ["status"] = comparison.Verdict switch
                {
                    Verdict.NotEqual when comparison.SimplifiedToZero => "conflict",
                    Verdict.Equal or Verdict.NotEqual => "solved",
                    _ => "inconclusive",
                },
            };
            Describe(response, comparison);
            response["left_parsed"] = left.Stringize();
            response["right_parsed"] = right.Stringize();
            response["note"] = comparison.Verdict switch
            {
                Verdict.Equal when comparison.Conditions.Count == 0 => "The two expressions are equal, and no condition of one is missing in the other.",
                Verdict.Equal =>
                    "The two expressions agree wherever both have a value, which is where 'conditions' " +
                    "hold. Name the conditions when you repeat this.",
                Verdict.NotEqual when comparison.SimplifiedToZero =>
                    "Symbolic simplification says these are equal, and evaluating the two sides at " +
                    "'witness' says they are not. The direct evaluation is the more trustworthy of the " +
                    "two, since it does not pass through a rewrite. Treat them as NOT equal, and treat " +
                    "the simplification as suspect.",
                Verdict.NotEqual =>
                    "The expressions differ at 'witness', where both have a value." +
                    (comparison.AgreesOnPositives
                        ? " No difference was found at positive inputs — the usual cause is a logarithm, " +
                          "square root or absolute value. If your domain is the positive numbers, this " +
                          "is not a refutation there, and not a proof either."
                        : "") +
                    (comparison.Witness is { IsSlight: true }
                        ? " By less than a millionth of their size, so if one side is a rounded decimal, ask " +
                          "am_compare_numeric how good it is."
                        : ""),
                Verdict.NoDifferenceFound =>
                    $"NOT a proof: no difference was found at {comparison.PointsAgreeing} real points, and " +
                    "it was not shown that the difference is 0. Do not report the two as equal on this alone." +
                    (comparison.ComplexWitness is null ? ""
                        : " They differ at the complex point 'differs_at_complex', so they are not equal for complex values."),
                _ => "Could not establish equality either way. Not proof of inequality.",
            };
            response["warnings"] = Warn([.. lw, .. rw]);
            return response;
        });
    }

    /// <summary>What a comparison showed, in the fields every tool that makes one answers with.</summary>
    private static void Describe(JsonObject response, Comparison comparison)
    {
        // Null where nothing was settled: "no difference found" is not "equal", and "we could not
        // check" is not "they differ".
        response["equal"] = comparison.Verdict switch { Verdict.Equal => true, Verdict.NotEqual => false, _ => null };
        response["verdict"] = comparison.Verdict switch
        {
            Verdict.Equal => comparison.Conditions.Count == 0 ? "equal" : "equal_under_conditions",
            Verdict.NotEqual => "not_equal",
            Verdict.NoDifferenceFound => "no_difference_found",
            _ => "unknown",
        };
        response["method"] = comparison.Verdict switch
        {
            Verdict.Equal => "exact: left - right simplified to 0",
            Verdict.NotEqual => "numeric: the two sides have different values at 'witness'",
            Verdict.NoDifferenceFound => $"numeric: sampled at {comparison.PointsAgreeing} real points, which is not a proof",
            _ => comparison.PointsUndecided > 0
                ? "inconclusive: the digits known of the two sides do not tell them apart or together"
                : "inconclusive: no point was found, in the time for it, where both sides could be evaluated",
        };
        response["difference"] = comparison.Difference.Stringize();
        response["points_agreeing"] = comparison.PointsAgreeing;

        response["conditions"] = Written(comparison.Conditions);
        if (comparison.Verdict == Verdict.NoDifferenceFound && !comparison.ConditionsAreKnown)
            response["conditions_note"] = "What one side asks for and the other does not was not worked out in the time for it.";

        response["witness"] = comparison.Witness is { } witness ? Point(witness.At) : null;
        if (comparison.Witness is { } at)
            response["values_at_witness"] = new JsonObject
            {
                ["left"] = at.Left,
                ["right"] = at.Right,
                ["difference"] = at.Difference,
            };
        if (comparison.ComplexWitness is { } complex) response["differs_at_complex"] = Point(complex.At);
        if (comparison.OneSided is { } point) response["one_side_has_no_value_at"] = Point(point);
        if (comparison.Verdict == Verdict.NotEqual && comparison.SimplifiedToZero) response["conflict"] = true;
        if (comparison.Verdict == Verdict.NotEqual && comparison.AgreesOnPositives) response["equal_only_on_positive_reals"] = true;
    }

    private static JsonArray Written(IEnumerable<Entity> conditions) =>
        [.. conditions.Select(condition => (JsonNode)condition.Stringize())];

    private static JsonObject Point(IReadOnlyDictionary<Variable, Entity> point)
    {
        var written = new JsonObject();
        foreach (var (variable, value) in point.OrderBy(pair => pair.Key.Name, StringComparer.Ordinal))
            written[variable.Name] = value.Stringize();
        return written;
    }

    private static JsonObject AreEqual(JsonObject args)
    {
        if (!TryParse(S(args, "left"), "left", false, out var left, out var lw, out var le))
            return le!;
        if (!TryParse(S(args, "right"), "right", false, out var right, out var rw, out var re))
            return re!;

        var steps = args.TryGetPropertyValue("steps", out var st) && st is not null
            ? st.GetValue<int>() : 20_000;
        if (steps is < 1 or > 1_000_000) return Fail("'steps' must be between 1 and 1000000");
        Domain domain;
        switch (S(args, "domain") ?? "complex")
        {
            case "complex": domain = Domain.Complex; break;
            case "real": domain = Domain.Real; break;
            default: return Fail("'domain' must be 'complex' or 'real'");
        }
        AngouriMath.Core.Transformations.Soundness weakest;
        switch (S(args, "weakest") ?? "sound")
        {
            case "sound": weakest = AngouriMath.Core.Transformations.Soundness.Sound; break;
            case "sound_under_assumptions": weakest = AngouriMath.Core.Transformations.Soundness.SoundUnderAssumptions; break;
            default: return Fail("'weakest' must be 'sound' or 'sound_under_assumptions'");
        }

        var budget = new AngouriMath.Core.Budgets.WorkBudget { Steps = steps };
        return FromOutcome(Guard.Run(() => Catalogue.AreEqual.Ask(left, right, budget, weakest, domain)), answer =>
        {
            var verdict = answer.Verdict switch
            {
                AngouriMath.Core.Transformations.EqualityVerdict.Equal => "equal",
                AngouriMath.Core.Transformations.EqualityVerdict.NotEqual => "not_equal",
                _ => "unknown",
            };
            // The rules join x / 0 and x / 0 + 1, and neither is anything.
            // Library: https://github.com/asc-community/AngouriMath/issues/1251
            // What is asked here comes after the answer, and has a bound of its own.
            var holds = verdict != "equal" ? null : Guard.Check(() => Tuple.Create(
                Comparison.HasNoValueAnywhere(left) || Comparison.HasNoValueAnywhere(right),
                Comparison.ConditionsOf(left, right, real: domain == Domain.Real)), BesideTheAnswer);
            var empty = holds is { Item1: true };
            // A witness is only passed on where the evaluator sees the difference too. The enclosures it
            // is found by take (-8)^(2/3 - 1/3) for a complex root, and its value is -2.
            var differs = verdict == "not_equal" && answer.Witness is { } claimed
                ? Guard.Check(() => Tuple.Create(Comparison.DifferAt(left, right, claimed)), BesideTheAnswer) : null;
            var unconfirmed = differs is { Item1: false };
            if (empty || unconfirmed) verdict = "unknown";
            // The rules' names say how it was proved and not where it holds.
            var conditions = Written(verdict == "equal" ? holds?.Item2 ?? [] : []);
            var assumptions = new JsonArray();
            foreach (var step in answer.Assumptions) assumptions.Add(step);
            var witness = !unconfirmed && answer.Witness is { } point ? Point(point) : null;
            var response = new JsonObject
            {
                // Unknown is "inconclusive", never false: not proved is not refuted.
                ["status"] = verdict == "unknown" ? "inconclusive" : "solved",
                ["verdict"] = verdict,
                ["equal"] = verdict switch { "equal" => true, "not_equal" => false, _ => null },
                ["justification"] = empty ? null : answer.Justification switch
                {
                    AngouriMath.Core.Transformations.Soundness.Sound => "sound",
                    AngouriMath.Core.Transformations.Soundness.SoundUnderAssumptions => "sound_under_assumptions",
                    _ => null,
                },
                ["assumptions"] = assumptions,
                ["conditions"] = conditions,
                ["witness"] = witness,
                ["budget"] = new JsonObject
                {
                    ["steps"] = answer.Budget.Steps,
                    ["completed"] = answer.Budget.Completed,
                    ["stopped_by"] = answer.Budget.Reason,
                },
                ["left_parsed"] = left.Stringize(),
                ["right_parsed"] = right.Stringize(),
                ["note"] = verdict switch
                {
                    "equal" when holds is null => "Proved equal wherever both sides have a value. Where that is was not worked " +
                        "out in the time for it, so 'conditions' is empty and there may be some.",
                    "equal" when answer.Assumptions.Count == 0 && conditions.Count == 0 => "Proved equal, with no side condition.",
                    "equal" when answer.Assumptions.Count == 0 => "Proved equal wherever both sides have a value, which is where 'conditions' hold.",
                    "equal" => "Proved equal by steps that hold only under conditions; 'assumptions' names the steps, and " +
                        "'conditions' what one side asks for to have a value and the other does not. " +
                        "Ask again with weakest='sound' for an unconditional answer.",
                    _ when unconfirmed => "Neither proved nor refuted: the point found against it is one where the library's " +
                        "two ways of evaluating disagree.",
                    _ when empty => "One side has no value whatever its variables are, so there is nothing to be equal.",
                    "not_equal" when differs is null => "The two sides differ, by one of the library's two ways of evaluating. " +
                        "The other was not asked, or did not answer in the time for it.",
                    "not_equal" => "The two sides differ at 'witness', where both are defined.",
                    _ => answer.Budget.Completed
                        ? "Neither proved nor refuted: the rules ran out of moves. Not proof of inequality."
                        : "Neither proved nor refuted before the budget ran out. Not proof of inequality; " +
                          "more 'steps' may settle it.",
                },
                ["warnings"] = Warn([.. lw, .. rw]),
            };
            return response;
        });
    }

    private static JsonObject TruthTable(JsonObject args)
    {
        if (!TryParse(S(args, "expression"), "expression", false,
                out var e, out var warnings, out var error))
            return error!;

        var names = A(args, "variables");
        var vars = names.Count > 0
            ? names.Select(Var).ToArray()
            : Catalogue.Variables.Ask(e).ToArray();

        if (vars.Length == 0) return Fail("no variables found in the expression");
        if (vars.Length > 12) return Fail($"{vars.Length} variables would need {1L << vars.Length} rows; cap is 12");

        return FromOutcome(Guard.Run(() =>
        {
            var table = Catalogue.TruthTable.Ask(e, vars);
            var satisfying = Catalogue.SatisfyingAssignments.Ask(e, vars);
            return (table, satisfying);
        }), r =>
        {
            var order = new JsonArray();
            foreach (var v in vars) order.Add(v.Stringize());

            var response = new JsonObject
            {
                ["status"] = r.table is null ? "failed" : "solved",
                ["parsed"] = e.Stringize(),
                ["variable_order"] = order,
                ["truth_table"] = r.table?.ToString(multilineFormat: true),
                ["satisfiable"] = r.satisfying is not null,
                ["satisfying_assignments"] = r.satisfying?.ToString(multilineFormat: true),
            };
            if (r.satisfying is null)
                response["note"] = "No assignment satisfies this expression — it is a contradiction.";
            if (warnings.Count > 0) response["warnings"] = Warn(warnings);
            return response;
        });
    }

    private static JsonObject SolveSystem(JsonObject args)
    {
        var equations = A(args, "equations");
        var statement = S(args, "statement");
        var variables = A(args, "variables");
        if (statement is not null && equations.Count > 0) return Fail("give 'equations' or 'statement', not both");
        if (statement is null && equations.Count == 0) return Fail("'equations' must not be empty");
        if (variables.Count == 0) return Fail("'variables' must not be empty");

        var parsed = new List<Entity>();
        var warnings = new List<string>();
        foreach (var eq in equations)
        {
            if (!TryParse(eq, "equations", false, out var e, out var w, out var error))
                return error!;

            // An equality, 'x + y = 3', is read by the library as 'x + y - 3 = 0'.
            parsed.Add(e);
            warnings.AddRange(w);
        }

        Entity? system = null;
        if (statement is not null)
        {
            if (!TryParse(statement, "statement", false, out var e, out var w, out var error))
                return error!;
            // A conjunct that is not an equation is declined by the library as well; naming it
            // here is what tells the caller why, where the library can only say null.
            if (EquationSystem.EquationsOf(e, out var notAnEquation) is null)
                return new JsonObject
                {
                    ["status"] = "declined",
                    ["note"] = $"'{notAnEquation!.Stringize()}' is not an equation, and solving the other " +
                        "conjuncts without it would answer a different question. Solve the statement for one " +
                        "variable with am_solve instead.",
                };
            system = e;
            warnings.AddRange(w);
        }

        return FromOutcome(Guard.Run(() => system is not null
            ? Catalogue.SolveConjunctionWithParameters.Ask(system, [.. variables.Select(Var)])
            : Catalogue.SolveSystemWithParameters.Ask(parsed, [.. variables.Select(Var)])), solved =>
        {
            var matrix = solved?.Rows;
            var order = new JsonArray();
            foreach (var v in variables) order.Add(v);

            var response = new JsonObject
            {
                ["status"] = matrix is null ? "declined" : "solved",
                ["variable_order"] = order,
                ["solutions"] = matrix?.ToString(multilineFormat: true),
                ["solution_count"] = matrix?.RowCount,
            };

            // A row is a family of solutions, one for each value of its parameters, and a caller
            // can only read it as one if it is told what the parameters are and what values they
            // take: n_1 is a whole number, t_1 any number.
            if (solved is not null)
            {
                var parameters = new JsonArray();
                foreach (var (parameter, domain) in solved.Parameters)
                    parameters.Add(new JsonObject { ["parameter"] = parameter.Stringize(), ["set"] = domain.Stringize() });
                response["parameters"] = parameters;
            }

            if (matrix is null)
                response["note"] = "No solution was returned. A nonlinear system can come " +
                    "back with nothing even when it has a solution, so absence here is not " +
                    "proof that the system is unsolvable.";

            if (warnings.Count > 0) response["warnings"] = Warn(warnings);
            return response;
        });
    }

    private static JsonObject CheckSteps(JsonObject args)
    {
        var raw = A(args, "steps");
        if (raw.Count < 2) return Fail("'steps' needs at least two entries to compare");

        var steps = new List<Entity>();
        var warnings = new List<string>();
        foreach (var step in raw)
        {
            if (!TryParse(step, "steps", false, out var e, out var w, out var error))
                return error!;
            steps.Add(e);
            warnings.AddRange(w);
        }

        return FromOutcome(Guard.Run(() => Analysis.CheckSteps(steps), 2 * Guard.DefaultTimeoutMs), checks =>
        {
            var rows = new JsonArray();
            var unproved = new JsonArray();
            int? firstBad = null;

            foreach (var check in checks)
            {
                var comparison = check.Comparison;
                var row = new JsonObject
                {
                    ["step"] = check.Index,
                    ["from"] = check.From,
                    ["to"] = check.To,
                };
                Describe(row, comparison);
                row["method"] = comparison.Verdict switch
                {
                    Verdict.Equal => "exact",
                    Verdict.Unknown => "inconclusive",
                    _ => "numeric",
                };
                if (comparison.Verdict == Verdict.Equal) row["difference"] = null;
                // A condition of the line written last is one the step brings in: the line before it
                // has a value where this one has none.
                if (comparison.ConditionsOfTheRight.Count > 0)
                    row["conditions_added_by_the_step"] = Written(comparison.ConditionsOfTheRight);
                rows.Add(row);

                if (firstBad is null && comparison.Verdict == Verdict.NotEqual) firstBad = check.Index;
                if (comparison.Verdict is Verdict.NoDifferenceFound or Verdict.Unknown) unproved.Add(check.Index);
            }

            var conditions = Written(checks.SelectMany(check => check.Comparison.Conditions).Distinct());

            var response = new JsonObject
            {
                ["status"] = firstBad is null && unproved.Count > 0 ? "inconclusive" : "solved",
                // Null where no step was refuted and one was not shown either.
                ["all_steps_valid"] = firstBad is not null ? false : unproved.Count > 0 ? null : true,
                ["first_invalid_step"] = firstBad,
                ["steps"] = rows,
                ["note"] = firstBad is not null
                    ? $"Step {firstBad} changes the value: see its 'witness'." +
                      (checks.Take(firstBad.Value - 1).All(check => check.Comparison.Verdict == Verdict.Equal)
                          ? " Everything before it holds, so the error is introduced exactly there."
                          : " A step before it is not shown, see 'unproved_steps', so the error may be earlier.")
                    : unproved.Count > 0
                        ? "No step was found to change the value, and that is NOT a proof of the working: " +
                          "of the steps in 'unproved_steps' it is only known that no difference was " +
                          "found at the points tried, if any could be. Write such a step out further."
                        : conditions.Count > 0
                            ? "Every step holds where 'conditions' do, and where one fails a line of the " +
                              "working has no value. Name the conditions with the result."
                            : "Every step preserves the value. The working is sound — note this " +
                              "checks equality, not whether the steps are the clearest route.",
            };
            response["unproved_steps"] = unproved;
            response["conditions"] = conditions;
            if (warnings.Count > 0) response["warnings"] = Warn(warnings);
            return response;
        });
    }

    private static JsonObject DomainCheck(JsonObject args)
    {
        if (!TryParse(S(args, "expression"), "expression", false,
                out var e, out var warnings, out var error))
            return error!;

        return FromOutcome(Guard.Run(() =>
        {
            Entity simplified;
            try { simplified = Catalogue.Simplify.Apply(e); }
            catch { simplified = e; }

            return (simplified, Hazards: Analysis.Hazards(e));
        }), r =>
        {
            // Each with a bound of its own, so that one that takes too long is the only one missing.
            var definedWhere = Guard.Check(() => Analysis.Conditions(e, r.simplified), BesideTheAnswer);
            var realWhere = Guard.Check(() => Comparison.RealWhere(e), BesideTheAnswer);
            var reality = Analysis.Reality(e);

            var conditions = new JsonArray();
            foreach (var c in definedWhere ?? Analysis.Guards(r.simplified)) conditions.Add(c);

            var hazards = new JsonArray();
            foreach (var h in r.Hazards)
                hazards.Add(new JsonObject { ["in"] = h.Where, ["risk"] = h.Risk });

            // The first of each. How many there are is beside them.
            static JsonArray Some(IReadOnlyList<IReadOnlyDictionary<Variable, Entity>> points) =>
                [.. points.Take(12).Select(point => (JsonNode)(point.Count == 0 ? "(constant)"
                    : string.Join(", ", point.Select(pair => $"{pair.Key.Name} = {pair.Value.Stringize()}"))))];

            var response = new JsonObject
            {
                ["status"] = "solved",
                ["parsed"] = e.Stringize(),
                ["simplified"] = r.simplified.Stringize(),
                ["conditions"] = conditions,
                ["hazards"] = hazards,
                ["real_where"] = realWhere is null ? null : Written(realWhere),
                ["not_real_at"] = Some(reality.ComplexAt),
                ["undefined_at"] = Some(reality.UndefinedAt),
                ["points_sampled"] = reality.Sampled,
                ["points_not_real"] = reality.ComplexAt.Count,
                ["points_undefined"] = reality.UndefinedAt.Count,
            };

            if (definedWhere is null)
                response["conditions_note"] = "Where the expression has a value was not worked out in the time for it: " +
                    "'conditions' holds only the guards of the simplified form, and there may be more.";
            else if (conditions.Count > 0)
                response["conditions_note"] = "AngouriMath derived these guards itself. They " +
                    "are part of the answer — dropping them makes the result wrong on the " +
                    "excluded points.";

            if (reality.ComplexAt.Count > 0 || reality.UndefinedAt.Count > 0)
                response["reality_note"] = "The expression leaves the reals at some sampled " +
                    "points. If it stands for a physical quantity, constrain the input " +
                    "range before using it — pass the constraint to am_solve alongside the " +
                    "equation.";
            else if (reality.Sampled == 0)
                response["reality_note"] = "No point could be evaluated in the time for it, so nothing is said of where the expression is real.";
            else
                response["reality_note"] = $"The expression was real at the {reality.Sampled} points tried. That does " +
                    "not show it is real everywhere" + (realWhere is null ? "." : ": read 'real_where', which is derived and not sampled.");

            if (warnings.Count > 0) response["warnings"] = Warn(warnings);
            return response;
        });
    }

    private static JsonObject Represent(JsonObject args)
    {
        var operation = S(args, "operation");
        if (string.IsNullOrWhiteSpace(operation)) return Fail("'operation' is required");

        return operation switch
        {
            "base" => RepresentBase(args),
            "fixed_point" => RepresentFixed(args),
            "from_fixed_point" => RepresentFromFixed(args),
            "ieee754" => RepresentIeee(args),
            "polar" => RepresentPolar(args),
            "rectangular" => RepresentRectangular(args),
            _ => Fail($"unknown operation '{operation}'"),
        };
    }

    private static JsonObject RepresentBase(JsonObject args)
    {
        var value = S(args, "value");
        if (string.IsNullOrWhiteSpace(value)) return Fail("'value' is required");

        var fromBase = args.TryGetPropertyValue("from_base", out var f) && f is not null
            ? f.GetValue<int>() : 10;
        if (!args.TryGetPropertyValue("to_base", out var t) || t is null)
            return Fail("'to_base' is required for operation 'base'");
        var toBase = t.GetValue<int>();

        if (fromBase is < 2 or > 36) return Fail("'from_base' must be between 2 and 36");
        if (toBase is < 2 or > 36) return Fail("'to_base' must be between 2 and 36");

        return FromOutcome(Guard.Run(() =>
        {
            var asDecimal = fromBase == 10
                ? value!.ToEntity()
                : Catalogue.FromBase.Ask(value!, fromBase);

            var real = (Number.Real)Catalogue.Evaluate.Ask(asDecimal);
            var converted = toBase == 10 ? real.Stringize() : Catalogue.ToBase.Ask(real, toBase);
            return (real, converted);
        }), r => new JsonObject
        {
            ["status"] = "solved",
            ["operation"] = "base",
            ["input"] = value,
            ["from_base"] = fromBase,
            ["to_base"] = toBase,
            ["decimal"] = r.real.Stringize(),
            ["result"] = r.converted,
        });
    }

    /// <summary>Evaluate an expression to an exact decimal, or explain why not.</summary>
    private static bool TryDecimal(JsonObject args, string key,
        out PeterO.Numbers.EDecimal value, out JsonObject? error)
    {
        value = PeterO.Numbers.EDecimal.Zero;
        if (!TryParse(S(args, key), key, false, out var e, out _, out error)) return false;

        if (!e.EvaluableNumerical)
        {
            error = Fail($"'{key}' must evaluate to a number; got '{e.Stringize()}'");
            return false;
        }

        var complex = e.EvalNumerical();
        if (!complex.ImaginaryPart.EDecimal.IsZero)
        {
            error = Fail($"'{key}' must be real; got '{complex.Stringize()}'");
            return false;
        }

        value = complex.RealPart.EDecimal;
        return true;
    }

    private static JsonObject RepresentFixed(JsonObject args)
    {
        if (!TryDecimal(args, "value", out var value, out var error)) return error!;

        var totalBits = args.TryGetPropertyValue("total_bits", out var tb) && tb is not null
            ? tb.GetValue<int>() : 16;
        if (!args.TryGetPropertyValue("fraction_bits", out var fb) || fb is null)
            return Fail("'fraction_bits' is required for 'fixed_point'");
        var fractionBits = fb.GetValue<int>();
        var signed = B(args, "signed", true);

        if (totalBits is < 2 or > 128) return Fail("'total_bits' must be between 2 and 128");
        if (fractionBits < 0 || fractionBits > totalBits)
            return Fail("'fraction_bits' must be between 0 and 'total_bits'");

        return FromOutcome(
            Guard.Run(() => Representations.ToFixed(value, totalBits, fractionBits, signed)),
            fixedPoint =>
            {
                var response = new JsonObject
                {
                    ["status"] = fixedPoint.Saturated ? "suspect" : "solved",
                    ["operation"] = "fixed_point",
                    ["format"] = $"Q{totalBits - fractionBits - (signed ? 1 : 0)}.{fractionBits}"
                                 + $" in {totalBits} bits, {(signed ? "signed" : "unsigned")}",
                    ["raw"] = fixedPoint.Raw.ToString(),
                    ["raw_hex"] = "0x" + fixedPoint.Raw.Abs().ToRadixString(16).ToUpperInvariant(),
                    ["represented_value"] = fixedPoint.Represented.Stringize(),
                    ["absolute_error"] = fixedPoint.Error.ToString(),
                    ["relative_error"] = fixedPoint.RelativeError.ToString(),
                    ["resolution"] = fixedPoint.Resolution.ToString(),
                    ["representable_range"] =
                        $"[{fixedPoint.Min}, {fixedPoint.Max}] raw",
                    ["saturated"] = fixedPoint.Saturated,
                };

                if (fixedPoint.Saturated)
                    response["note"] = "The value does not fit and was clamped to the limit. " +
                        "On most processors this is a design-time bug rather than something " +
                        "to accept — widen the word, or move the binary point.";
                else
                    response["note"] = "'represented_value' is exact: an integer over a power " +
                        "of two is a rational, so there is no second rounding. Use " +
                        "am_compare_numeric to see what this quantisation costs across your " +
                        "operating range rather than at a single point.";

                return response;
            });
    }

    private static JsonObject RepresentFromFixed(JsonObject args)
    {
        if (!TryDecimal(args, "value", out var value, out var error)) return error!;
        if (!args.TryGetPropertyValue("fraction_bits", out var fb) || fb is null)
            return Fail("'fraction_bits' is required for 'from_fixed_point'");
        var fractionBits = fb.GetValue<int>();
        if (fractionBits is < 0 or > 128) return Fail("'fraction_bits' must be between 0 and 128");

        var raw = value.ToEInteger();

        return FromOutcome(
            Guard.Run(() => Representations.FromFixed(raw, fractionBits)),
            v => new JsonObject
            {
                ["status"] = "solved",
                ["operation"] = "from_fixed_point",
                ["raw"] = raw.ToString(),
                ["fraction_bits"] = fractionBits,
                ["result"] = v.Stringize(),
                ["approximate"] = v.EvaluableNumerical
                    ? Catalogue.EvaluateNumerically.Ask(v).RealPart.EDecimal.ToDouble().ToString("R")
                    : null,
            });
    }

    private static JsonObject RepresentIeee(JsonObject args)
    {
        if (!TryDecimal(args, "value", out var value, out var error)) return error!;
        var single = (S(args, "precision") ?? "double") == "single";

        return FromOutcome(
            Guard.Run(() => Representations.Decompose(value, single)),
            ieee => new JsonObject
            {
                ["status"] = "solved",
                ["operation"] = "ieee754",
                ["precision"] = single ? "single (32-bit)" : "double (64-bit)",
                ["bits"] = ieee.Bits,
                ["hex"] = ieee.Hex,
                ["sign"] = ieee.Sign,
                ["exponent_raw"] = ieee.RawExponent,
                ["exponent_unbiased"] = ieee.UnbiasedExponent,
                ["mantissa_hex"] = ieee.MantissaHex,
                ["exact_value"] = ieee.ExactValue,
                ["error_vs_input"] = ieee.Error.ToString(),
                ["classification"] = ieee.Classification,
                ["note"] = "'exact_value' is what the format actually stores, not a rounded " +
                    "display of it. That difference is the whole reason 0.1 + 0.2 does not " +
                    "equal 0.3.",
            });
    }

    private static JsonObject RepresentPolar(JsonObject args)
    {
        if (!TryParse(S(args, "value"), "value", false,
                out var e, out var warnings, out var error))
            return error!;

        return FromOutcome(Guard.Run(() =>
        {
            var evaluated = Catalogue.Evaluate.Ask(e);
            if (evaluated is not Number.Complex complex)
                throw new ArgumentException($"'{e.Stringize()}' is not a number");

            return Representations.ToPolar(complex.RealPart, complex.ImaginaryPart);
        }), polar =>
        {
            var response = new JsonObject
            {
                ["status"] = "solved",
                ["operation"] = "polar",
                ["magnitude"] = polar.Magnitude.Stringize(),
                ["phase_radians"] = polar.Phase.Stringize(),
                ["phase_degrees"] = polar.PhaseDegrees.Stringize(),
                ["note"] = "Phase is quadrant-corrected — arctan alone would report the same " +
                    "angle for 1+i and -1-i.",
            };
            if (warnings.Count > 0) response["warnings"] = Warn(warnings);
            return response;
        });
    }

    private static JsonObject RepresentRectangular(JsonObject args)
    {
        if (!TryParse(S(args, "magnitude"), "magnitude", false,
                out var magnitude, out var warnings, out var magnitudeError))
            return magnitudeError!;
        if (!TryParse(S(args, "phase"), "phase", false,
                out var phase, out var more, out var phaseError))
            return phaseError!;
        warnings.AddRange(more);

        return FromOutcome(
            Guard.Run(() => Representations.FromPolar(magnitude, phase)),
            rectangular =>
            {
                var response = new JsonObject
                {
                    ["status"] = "solved",
                    ["operation"] = "rectangular",
                    ["result"] = rectangular.Stringize(),
                    ["latex"] = Catalogue.Latex.Ask(rectangular),
                };
                if (warnings.Count > 0) response["warnings"] = Warn(warnings);
                return response;
            });
    }

    private static JsonObject MatrixOp(JsonObject args)
    {
        var operation = S(args, "operation");
        if (string.IsNullOrWhiteSpace(operation)) return Fail("'operation' is required");

        args.TryGetPropertyValue("matrix", out var aNode);
        var a = Matrices.Parse(aNode, "matrix");
        if (a.Value is null) return Fail(a.Error!);

        var needsSecond = operation is "multiply" or "add" or "subtract" or "tensor_product";
        Matrix? b = null;
        var warnings = new List<string>(a.Warnings);

        if (needsSecond)
        {
            args.TryGetPropertyValue("matrix_b", out var bNode);
            var parsedB = Matrices.Parse(bNode, "matrix_b");
            if (parsedB.Value is null)
                return Fail(parsedB.Error ?? $"'{operation}' needs 'matrix_b'");
            b = parsedB.Value;
            warnings.AddRange(parsedB.Warnings);
        }

        var exponent = args.TryGetPropertyValue("exponent", out var e) && e is not null
            ? e.GetValue<int>() : -1;
        if (operation == "power" && exponent < 0)
            return Fail("'power' needs a non-negative 'exponent'");

        var guards = new List<string>();

        return FromOutcome(Guard.Run<object?>(() => operation switch
        {
            "determinant" => Catalogue.Determinant.Ask(a.Value) is { } det ? CleanScalar(det, guards) : null,
            "inverse" => Catalogue.Inverse.Ask(a.Value) is { } inv ? CleanGrid(Simplified(inv), guards) : null,
            "transpose" => Simplified(Catalogue.Transpose.Ask(a.Value)),
            "rank" => Catalogue.Rank.Ask(a.Value),
            "rref" => Simplified(Catalogue.ReducedRowEchelonForm.Ask(a.Value)),
            "trace" => Catalogue.Trace.Ask(a.Value) is { } trace ? Catalogue.Simplify.Apply(trace) : null,
            "multiply" => Simplified(a.Value * b!),
            "add" => Simplified(a.Value + b!),
            "subtract" => Simplified(a.Value - b!),
            "tensor_product" => Simplified(Catalogue.TensorProduct.Ask(a.Value, b!)),
            "power" => Simplified(a.Value.Pow(exponent)),
            _ => throw new ArgumentException($"unknown operation '{operation}'"),
        }), value =>
        {
            var response = new JsonObject
            {
                ["status"] = value is null ? "declined" : "solved",
                ["operation"] = operation,
                ["shape"] = $"{a.Value.RowCount}x{a.Value.ColumnCount}",
            };

            switch (value)
            {
                case Matrix m:
                    response["result"] = Matrices.Render(m);
                    response["shape_out"] = $"{m.RowCount}x{m.ColumnCount}";
                    response["pretty"] = m.ToString(multilineFormat: true);
                    response["latex"] = Catalogue.Latex.Ask(m);
                    break;
                case Entity scalar:
                    response["result"] = scalar.Stringize();
                    response["latex"] = Catalogue.Latex.Ask(scalar);
                    break;
                case int rank:
                    response["result"] = rank;
                    break;
                case null:
                    response["note"] = operation switch
                    {
                        "determinant" or "trace" => "The matrix is not square.",
                        "inverse" => "No inverse: the matrix is singular or not square.",
                        _ => "The operation produced no result.",
                    };
                    break;
            }

            if (guards.Count > 0)
            {
                var dropped = new JsonArray();
                foreach (var g in guards.Distinct()) dropped.Add(g);
                response["dropped_guards"] = dropped;
                response["dropped_guards_note"] = Matrices.GuardNote;
                if (operation == "inverse")
                    response["inverse_condition"] =
                        "The inverse exists exactly when the determinant is non-zero; that " +
                        "is the real condition, not the pivot guards listed above.";
            }

            if (warnings.Count > 0) response["warnings"] = Warn(warnings);
            return response;
        });

        static Entity CleanScalar(Entity e, List<string> sink)
        {
            var (value, found) = Matrices.Clean(e);
            sink.AddRange(found);
            return value;
        }

        static Matrix CleanGrid(Matrix m, List<string> sink)
        {
            var (value, found) = Matrices.Clean(m);
            sink.AddRange(found);
            return value;
        }

        static Matrix Simplified(Matrix m)
        {
            // Products and tensor products come back littered with `1/sqrt(2) * 1` and the
            // like — correct, unreadable, and awkward to compare. Tidy each entry, but never
            // at the cost of losing one.
            var grid = new Entity[m.RowCount, m.ColumnCount];
            for (var i = 0; i < m.RowCount; i++)
                for (var j = 0; j < m.ColumnCount; j++)
                {
                    try { grid[i, j] = Catalogue.Simplify.Apply(m[i, j]); }
                    catch { grid[i, j] = m[i, j]; }
                }
            return MathS.Matrix(grid);
        }
    }

    private static JsonObject Eigenvalues(JsonObject args)
    {
        args.TryGetPropertyValue("matrix", out var node);
        var parsed = Matrices.Parse(node, "matrix");
        if (parsed.Value is null) return Fail(parsed.Error!);

        var a = parsed.Value;
        if (a.RowCount != a.ColumnCount)
            return Fail($"eigenvalues need a square matrix; this one is {a.RowCount}x{a.ColumnCount}");

        return FromOutcome(Guard.Run(() => Matrices.Compute(a, Var("lambda"))), eigen =>
        {
            var raw = eigen.Roots?.Stringize();
            var declined = eigen.Roots is null
                           || raw is null
                           || Guard.IsDeclined(raw)
                           || raw.Contains("solve(", StringComparison.Ordinal);

            var response = new JsonObject
            {
                ["status"] = declined ? "declined" : "solved",
                ["shape"] = $"{a.RowCount}x{a.ColumnCount}",
                ["characteristic_polynomial"] = eigen.CharacteristicPolynomial.Stringize(),
                ["characteristic_polynomial_latex"] = Catalogue.Latex.Ask(eigen.CharacteristicPolynomial),
                ["eigenvalues"] = raw,
            };

            if (eigen.Roots is Set.FiniteSet finite)
            {
                var values = new JsonArray();
                foreach (var root in finite) values.Add(root.Stringize());
                response["eigenvalue_list"] = values;
                response["count"] = finite.Count;
                response["note"] = "Repeated roots appear once — this is the set of distinct " +
                    "eigenvalues, not a list with algebraic multiplicity.";
            }

            if (declined)
                response["note"] = "The characteristic polynomial could not be solved in " +
                    "closed form. Above degree 4 with symbolic entries that is expected and " +
                    "not a defect: no general radical solution exists (Abel-Ruffini). The " +
                    "polynomial itself is returned and is still useful.";

            if (eigen.DroppedGuards.Count > 0)
            {
                var dropped = new JsonArray();
                foreach (var g in eigen.DroppedGuards) dropped.Add(g);
                response["dropped_guards"] = dropped;
                response["dropped_guards_note"] =
                    "The determinant routine divides by pivots and leaves a `provided` guard " +
                    "for each. On a symbolic matrix those are artefacts of the algorithm, not " +
                    "mathematics — [[0,J],[J,0]] would otherwise report its eigenvalues as " +
                    "'J provided not J = 0', excluding a perfectly valid case. They are " +
                    "listed here rather than silently discarded.";
            }

            if (parsed.Warnings.Count > 0) response["warnings"] = Warn(parsed.Warnings);
            return response;
        });
    }

    private static JsonObject CompareNumeric(JsonObject args)
    {
        if (!TryParse(S(args, "reference"), "reference", false,
                out var reference, out var warnings, out var referenceError))
            return referenceError!;
        if (!TryParse(S(args, "approximation"), "approximation", false,
                out var approximation, out var moreWarnings, out var approximationError))
            return approximationError!;
        warnings.AddRange(moreWarnings);

        var variable = S(args, "variable");
        if (string.IsNullOrWhiteSpace(variable)) return Fail("'variable' is required");

        if (!args.TryGetPropertyValue("from", out var f) || f is null) return Fail("'from' is required");
        if (!args.TryGetPropertyValue("to", out var t) || t is null) return Fail("'to' is required");
        var from = f.GetValue<double>();
        var to = t.GetValue<double>();
        if (double.IsNaN(from) || double.IsNaN(to)) return Fail("'from' and 'to' must be numbers");
        if (to < from) return Fail("'to' must not be less than 'from'");

        var samples = args.TryGetPropertyValue("samples", out var s) && s is not null
            ? s.GetValue<int>() : 200;
        if (samples is < 2 or > 10000) return Fail("'samples' must be between 2 and 10000");

        return FromOutcome(
            Guard.Run(() => Numeric.Diverge(reference, approximation, Var(variable!),
                from, to, samples)),
            divergence =>
            {
                if (divergence is null)
                    return new JsonObject
                    {
                        ["status"] = "declined",
                        ["note"] = "Neither expression could be evaluated at any sample " +
                            "point in that interval. Check for free variables other than " +
                            $"'{variable}', or an interval where both are undefined.",
                    };

                var response = new JsonObject
                {
                    ["status"] = "solved",
                    ["interval"] = $"[{from}, {to}]",
                    ["samples_used"] = divergence.Sampled,
                    ["samples_skipped"] = divergence.Skipped,
                    ["max_absolute_error"] = divergence.MaxAbsolute,
                    ["max_absolute_error_at"] = divergence.MaxAbsoluteAt,
                    // Null where the reference is 0 at every sample: 0 would say there is no error.
                    ["max_relative_error"] = divergence.MaxRelative,
                    ["max_relative_error_at"] = divergence.MaxRelativeAt,
                    ["samples_without_relative_error"] = divergence.WithoutRelative,
                    ["rms_error"] = divergence.RootMeanSquare,
                    ["samples_complex"] = divergence.Complex,
                };

                if (divergence.Complex > 0)
                    response["complex_note"] =
                        $"{divergence.Complex} of {divergence.Sampled} evaluated points were " +
                        "NOT real — a logarithm or even root took its principal branch on a " +
                        "negative argument. The errors above compare complex magnitudes, " +
                        "which is probably not what you meant if this stands for a physical " +
                        "quantity. Narrow the interval, or run am_domain_check first.";

                if (divergence.WithoutRelative > 0)
                    response["relative_error_note"] =
                        $"The reference is 0 and the approximation is not at {divergence.WithoutRelative} of the " +
                        "sampled points, where there is no relative error to give. Read the absolute error there.";

                if (divergence.Skipped > 0)
                    response["skipped_note"] =
                        $"{divergence.Skipped} of {samples} points were undefined for one " +
                        "side or the other and were excluded. A large count here means the " +
                        "interval crosses a singularity or leaves the reals — the error " +
                        "figures describe only the part that was evaluable.";

                response["interpretation_note"] =
                    "Sampling proves nothing between the samples. A smooth approximation is " +
                    "well characterised by this; one with a narrow spike is not. Raise " +
                    "'samples', or use am_domain_check to find where the reference misbehaves.";

                if (warnings.Count > 0) response["warnings"] = Warn(warnings);
                return response;
            });
    }

    private static JsonObject Substitute(JsonObject args)
    {
        if (!TryParse(S(args, "expression"), "expression", false,
                out var e, out var warnings, out var error))
            return error!;

        if (args["substitutions"] is not JsonObject subs || subs.Count == 0)
            return Fail("'substitutions' must be a non-empty map of variable -> expression");

        var replacements = new List<(string Name, Entity Value)>();
        foreach (var (key, value) in subs)
        {
            if (value is null) continue;
            if (!TryParse(value.GetValue<string>(), $"substitutions.{key}", false,
                    out var replacement, out var more, out var subError))
                return subError!;
            replacements.Add((key, replacement));
            warnings.AddRange(more);
        }

        var alsoSimplify = B(args, "simplify");

        return FromOutcome(Guard.Run(() =>
        {
            var result = e;
            foreach (var (name, value) in replacements)
                result = Catalogue.Substitute.Apply(result, Var(name), value);

            // Substitution alone is deliberately structural — no InnerSimplified, no
            // Evaled. Seeing the unreduced shape is the entire reason to use this rather
            // than am_evaluate.
            return alsoSimplify ? Catalogue.Simplify.Apply(result) : result;
        }), r =>
        {
            var response = Respond(e, r, warnings);
            var applied = new JsonArray();
            foreach (var (name, value) in replacements)
                applied.Add($"{name} := {value.Stringize()}");
            response["applied"] = applied;

            if (!alsoSimplify)
                response["note"] = "Substituted structurally, not simplified — pass " +
                    "simplify: true, or send the result to am_simplify, if you want it reduced.";

            var remaining = new JsonArray();
            foreach (var v in Catalogue.Variables.Ask(r)) remaining.Add(v.Stringize());
            response["free_variables"] = remaining;

            return response;
        });
    }

    private static JsonObject Rewrite(JsonObject args, bool expand)
    {
        if (!TryParse(S(args, "expression"), "expression", false,
                out var e, out var warnings, out var error))
            return error!;

        return FromOutcome(
            Guard.Run(() => expand ? Catalogue.Expand.Apply(e) : Catalogue.Factorize.Apply(e)),
            r => Respond(e, r, warnings));
    }

    private static JsonObject Series(JsonObject args)
    {
        if (!TryParse(S(args, "expression"), "expression", false,
                out var e, out var warnings, out var error))
            return error!;

        var variable = S(args, "variable");
        if (string.IsNullOrWhiteSpace(variable)) return Fail("'variable' is required");

        if (!args.TryGetPropertyValue("degree", out var d) || d is null)
            return Fail("'degree' is required");
        var degree = d.GetValue<int>();
        if (degree is < 1 or > 30) return Fail("'degree' must be between 1 and 30");

        var aroundText = S(args, "around");
        Entity? around = null;
        if (!string.IsNullOrWhiteSpace(aroundText))
        {
            if (!TryParse(aroundText, "around", false, out var point, out _, out var pointError))
                return pointError!;
            around = point;
        }

        return FromOutcome(Guard.Run(() =>
        {
            var v = Var(variable!);
            var raw = Catalogue.Series.Ask(e, v, degree, around);

            // The raw series keeps factorials unevaluated (`... / 3!`), so it is unreadable
            // until reduced.
            return Catalogue.Simplify.Apply(Catalogue.Normalize.Apply(raw));
        }), r =>
        {
            var response = Respond(e, r, warnings);
            response["degree"] = degree;
            response["around"] = around?.Stringize() ?? "0";
            response["kind"] = around is null ? "Maclaurin" : "Taylor";
            response["truncation_note"] =
                "This is a truncated series: it agrees with the original near the expansion " +
                "point and diverges away from it. There is no error bound here — treat it as " +
                "an approximation whose validity you must argue separately.";
            return response;
        });
    }

    private static JsonObject NumberTheory(JsonObject args)
    {
        var operation = S(args, "operation");
        if (string.IsNullOrWhiteSpace(operation)) return Fail("'operation' is required");

        if (!TryParse(S(args, "value"), "value", false, out var e, out var warnings, out var error))
            return error!;

        if (e.Evaled is not Number.Integer a)
            return Fail($"'value' must evaluate to an integer; got '{e.Stringize()}'");

        Number.Integer? b = null;
        if (operation == "gcd")
        {
            if (!TryParse(S(args, "value_b"), "value_b", false,
                    out var second, out var moreWarnings, out var secondError))
                return secondError!;
            if (second.Evaled is not Number.Integer parsedB)
                return Fail("'value_b' must evaluate to an integer");
            b = parsedB;
            warnings.AddRange(moreWarnings);
        }

        return FromOutcome(Guard.Run<object>(() => operation switch
        {
            "factorize" => Catalogue.PrimeFactorization.Ask(a).ToList(),
            "totient" => Catalogue.Totient.Ask(a),
            "gcd" => Catalogue.GreatestCommonDivisor.Ask(a, b!),
            "count_divisors" => Catalogue.DivisorCount.Ask(a),
            "is_prime" => Catalogue.IsPrime.Ask(a),
            _ => throw new ArgumentException($"unknown operation '{operation}'"),
        }), value =>
        {
            var response = new JsonObject
            {
                ["status"] = "solved",
                ["operation"] = operation,
                ["input"] = a.Stringize(),
            };

            if (value is List<(Number.Integer Prime, Number.Integer Power)> factors)
            {
                var listed = new JsonArray();
                foreach (var (prime, power) in factors)
                    listed.Add(new JsonObject
                    {
                        ["prime"] = prime.Stringize(),
                        ["power"] = power.Stringize(),
                    });
                response["factors"] = listed;
                response["result"] = string.Join(" * ", factors.Select(f =>
                    f.Power.Stringize() == "1"
                        ? f.Prime.Stringize()
                        : $"{f.Prime.Stringize()}^{f.Power.Stringize()}"));
            }
            else
            {
                response["result"] = value.ToString();
            }

            if (warnings.Count > 0) response["warnings"] = Warn(warnings);
            return response;
        });
    }

    private static JsonObject ClassifyFormula(JsonObject args)
    {
        if (!TryParse(S(args, "expression"), "expression", false,
                out var e, out var warnings, out var error))
            return error!;

        var (guesses, signatures, features) = Classify.Analyse(e);

        var ranked = new JsonArray();
        foreach (var g in guesses)
            ranked.Add(new JsonObject
            {
                ["field"] = g.Field,
                ["score"] = g.Score,
                ["because"] = g.Because,
            });

        var recognised = new JsonArray();
        foreach (var s in signatures) recognised.Add(s);

        var observed = new JsonArray();
        foreach (var f in features) observed.Add(f);

        var symbols = new JsonArray();
        foreach (var v in Catalogue.Variables.Ask(e)) symbols.Add(v.Stringize());

        var response = new JsonObject
        {
            ["status"] = "solved",
            ["parsed"] = e.Stringize(),
            ["symbols"] = symbols,
            ["features"] = observed,
            ["recognised_forms"] = recognised,
            ["likely_fields"] = ranked,
            ["caveat"] = "Inferred from symbol naming conventions, not from meaning. The " +
                "same letter means different things in different fields; report this as a " +
                "guess, not a fact.",
        };

        if (guesses.Count == 0)
            response["note"] = "Nothing distinctive enough to guess from. The symbols are " +
                "too generic, or the formula is pure mathematics with no domain markers.";

        if (warnings.Count > 0) response["warnings"] = Warn(warnings);
        return response;
    }

    private static JsonObject ToSympy(JsonObject args)
    {
        if (!TryParse(S(args, "expression"), "expression", false,
                out var e, out var warnings, out var error))
            return error!;

        var response = new JsonObject
        {
            ["status"] = "solved",
            ["parsed"] = e.Stringize(),
            ["sympy"] = Catalogue.Sympy.Ask(e),
        };
        if (warnings.Count > 0) response["warnings"] = Warn(warnings);
        return response;
    }
}
