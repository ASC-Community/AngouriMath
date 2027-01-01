//
// Copyright (c) 2019-2027 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;
using Xunit.Abstractions;

namespace AngouriMath.Mcp.Tests;

/// <summary>
/// Pairs of expressions whose relation is known by construction, put to <c>am_verify_equal</c> and
/// to <c>am_check_steps</c> in both orders. Listed cases find what somebody thought of. These find
/// a bend at a number nobody listed.
/// </summary>
/// <remarks>
/// Each pair is written from a random polynomial and a random number <c>c</c>, and is one of four
/// kinds over the real numbers: equal everywhere, equal only on one side of <c>c</c>, different by
/// a tiny amount, or equal except where a divisor is zero or a condition fails. An answer is wrong
/// when it says equal of the second or the third kind, or of the fourth without naming a
/// condition, or not equal of the first or the fourth. Not deciding is not wrong, and is counted.
/// Set <c>MCP_PAIRS</c> for more pairs of each kind than the suite asks.
/// </remarks>
public sealed class GeneratedPairsTest(ITestOutputHelper output)
{
    private enum Kind { Equal, OnlyInARegion, ByATinyAmount, UnderACondition }

    private sealed class Pairs(int seed)
    {
        private readonly Random random = new(seed);

        private string Pick(params string[] from) => from[random.Next(from.Length)];

        private string Number() => Pick("1", "2", "3", "5", "7", "10", "12", "25", "100", "1000", "(1/3)", "(7/2)", "(1/1000)");

        // c with its sign, as a shift of x: 'x - 10' or 'x + 10'.
        private string Shift() => $"x {Pick("-", "+")} {Number()}";

        private string Polynomial() => Pick($"{Number()} * x", $"x^2 - {Number()}", $"{Number()} * x^3 + x", Number(), "0", $"x * y + {Number()}");

        public (string Left, string Right) Next(Kind kind)
        {
            var (shift, polynomial, number, other) = (Shift(), Polynomial(), Number(), Number());
            var (left, right) = kind switch
            {
                Kind.Equal => random.Next(6) switch
                {
                    0 => ($"(x + {number}) * (x - {other})", $"x^2 + {number} * x - {other} * x - {number} * {other}"),
                    1 => ($"({shift})^2", $"x^2 + 2 * x * ({shift} - x) + ({shift} - x)^2"),
                    2 => ($"sqrt(({shift})^2)", $"abs({shift})"),
                    3 => ($"sin({number} * x)^2", $"1 - cos({number} * x)^2"),
                    4 => ($"abs({shift})", $"abs(-({shift}))"),
                    _ => ($"e^({shift})", $"e^x * e^({shift} - x)"),
                },
                Kind.OnlyInARegion => random.Next(10) switch
                {
                    0 => ($"abs({shift})", $"{shift}"),
                    1 => ($"abs({shift})", $"-({shift})"),
                    2 => ($"sqrt(({shift})^2)", $"{shift}"),
                    3 => ($"sgn({shift})", Pick("1", "-1")),
                    4 => ($"ln(({shift})^2)", $"2 * ln({shift})"),
                    5 => ($"floor(x / {number})", Pick("0", "-1")),
                    6 => ($"max(x, {number})", Pick("x", number)),
                    7 => ("abs(x - y)", "x - y"),
                    8 => ($"abs(x^2 - {number})", $"x^2 - {number}"),
                    _ => ($"arcsin(sin(x / {number}))", $"x / {number}"),
                },
                Kind.ByATinyAmount => random.Next(3) switch
                {
                    0 => ("x", $"x + {number} / 10^{random.Next(7, 60)}"),
                    1 => ($"sin({number} * x)", $"sin({number} * x) - 10^(-{random.Next(7, 60)})"),
                    _ => ($"{number} * x", $"{number} * x * (1 + 10^(-{random.Next(7, 60)}))"),
                },
                _ => random.Next(6) switch
                {
                    0 => ($"({shift}) / ({shift})", "1"),
                    1 => ($"(x^2 - {number}^2) / (x - {number})", $"x + {number}"),
                    2 => ($"(x provided x > {number})", "x"),
                    3 => ($"x * ({shift})^2 / ({shift})", $"x * ({shift})"),
                    4 => ("x * y / y", "x"),
                    _ => ($"({shift})^0", "1"),
                },
            };
            return polynomial == "0" ? (left, right) : ($"{left} + {polynomial}", $"{right} + {polynomial}");
        }
    }

    private static bool NamesACondition(JsonObject answer) => answer["conditions"] is JsonArray { Count: > 0 };

    private static string? WrongIn(Kind kind, JsonObject answer) => (kind, (bool?)answer["equal"]) switch
    {
        (Kind.OnlyInARegion or Kind.ByATinyAmount, true) => "wrong equal",
        (Kind.UnderACondition, true) when !NamesACondition(answer) => "equal without its condition",
        (Kind.Equal, true) when NamesACondition(answer) => "a condition where there is none",
        (Kind.Equal or Kind.UnderACondition, false) => "wrong not equal",
        _ => null,
    };

    [Fact]
    public void NoVerdictSaysMoreThanIsTrue()
    {
        var each = int.TryParse(Environment.GetEnvironmentVariable("MCP_PAIRS"), out var asked) ? asked : 15;
        var pairs = new Pairs(20270101);
        var (wrong, examples) = (0, new List<string>());

        foreach (var kind in Enum.GetValues<Kind>())
        {
            var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
            void Count(string tool, string left, string right, JsonObject answer)
            {
                var fault = WrongIn(kind, answer);
                var verdict = $"{tool}: {fault ?? ((bool?)answer["equal"] switch { true => "equal", false => "not equal", _ => "not decided" })}";
                counts[verdict] = counts.GetValueOrDefault(verdict) + 1;
                if (fault is null) return;
                wrong++;
                if (examples.Count < 40) examples.Add($"{kind}, {verdict}: {left} | {right}");
            }

            for (var i = 0; i < each; i++)
            {
                var (left, right) = pairs.Next(kind);
                if (i % 2 == 1) (left, right) = (right, left);
                Count("am_verify_equal", left, right, Mcp.Call("am_verify_equal",
                    $$"""{"left":{{JsonSerializer.Serialize(left)}},"right":{{JsonSerializer.Serialize(right)}}}"""));
                var steps = Mcp.Call("am_check_steps", $$"""{"steps":[{{JsonSerializer.Serialize(left)}},{{JsonSerializer.Serialize(right)}}]}""");
                if (steps["steps"] is JsonArray rows) Count("am_check_steps", left, right, rows[0]!.AsObject());
                else Count("am_check_steps", left, right, steps);
            }
            output.WriteLine($"{kind}, {each} pairs: {string.Join(", ", counts.Select(count => $"{count.Key} {count.Value}"))}");
        }

        foreach (var example in examples) output.WriteLine(example);
        Assert.True(wrong == 0, $"{wrong} wrong verdicts, the first of them:\n{string.Join("\n", examples)}");
    }
}
