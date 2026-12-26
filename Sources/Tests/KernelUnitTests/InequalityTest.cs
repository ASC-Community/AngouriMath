//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using AngouriMath.Kernel;
using AngouriMath.Kernel.Json;
using Xunit;

namespace AngouriMath.KernelTests;

public class InequalityTest
{
    private const string All = "(-infinity, infinity)";

    private static JsonNode Answer(string claim, JsonNode? forAll, string[]? solution)
    {
        // "x^2 >= 1", with spaces around the relation
        var parts = claim.Split([" <= ", " >= ", " != ", " < ", " > ", " = "], StringSplitOptions.None);
        var request = new JsonObject { ["left"] = parts[0], ["relation"] = claim[parts[0].Length..^parts[1].Length].Trim(), ["right"] = parts[1] };
        if (forAll is not null) request["for_all"] = forAll;
        if (solution is not null) request["solution"] = new JsonArray([.. solution.Select(one => (JsonNode)one)]);
        return JsonNode.Parse(Claims.Check(request.ToJsonString()))!;
    }
    private static string? ForAll(string claim) => (string?)Answer(claim, "x", null)["status"];
    private static string? Status(string claim, params string[] solution) => (string?)Answer(claim, null, solution)["status"];

    // ---- whole requests

    [Theory]
    [InlineData("""{"left": "x^4 + 1", "relation": ">", "right": "x", "for_all": ["x"]}""",
        """{"status":"proved","claim":"for every real x: x^4 + 1 > x"}""")]
    [InlineData("""{"left": "x + 1/x", "relation": ">=", "right": "2", "for_all": "x"}""",
        """{"status":"refuted","reason":"for x = -4 the right side is larger","claim":"for every real x for which both sides have a value: (x^2 + 1)/x >= 2"}""")]
    [InlineData("""{"left": "x^2 + 1", "relation": ">", "right": "-1/x^2", "for_all": "x"}""",
        """{"status":"proved","claim":"for every real x for which both sides have a value: x^2 + 1 > -1/x^2"}""")]
    [InlineData("""{"left": "(x^3 - 2)^2", "relation": ">", "right": "0", "for_all": "x"}""",
        """{"status":"refuted","reason":"for one x in (1, 2) the two sides are equal","claim":"for every real x: x^6 - 4*x^3 + 4 > 0"}""")]
    [InlineData("""{"left": "x^2", "relation": ">", "right": "2", "solution": ["(-infinity, -sqrt(2))", "(sqrt(2), infinity)"]}""",
        """{"status":"proved","claim":"the real solutions of x^2 > 2 are exactly the numbers in: (-infinity, 0 - sqrt(2)); (0 + sqrt(2), infinity)"}""")]
    [InlineData("""{"left": "x^2", "relation": ">=", "right": "2", "solution": ["(-infinity, -sqrt(2)]", "(sqrt(2), infinity)"]}""",
        """{"status":"refuted","reason":"for x = 0 + sqrt(2) the two sides are equal, and this x is not in the set","claim":"the real solutions of x^2 >= 2 are exactly the numbers in: (-infinity, 0 - sqrt(2)]; (0 + sqrt(2), infinity)"}""")]
    [InlineData("""{"left": "x^3", "relation": ">", "right": "2", "solution": ["((1, 2), infinity)"]}""",
        """{"status":"proved","claim":"the real solutions of x^3 > 2 are exactly the numbers in: ((1, 2), infinity). Here an interval as an end is the one x in it for which the two sides are equal or one has no value"}""")]
    [InlineData("""{"left": "x/(x^3 - 2)", "relation": "=", "right": "x/(x^3 - 2)", "solution": ["(-infinity, (1, 2))", "((1, 2), infinity)"]}""",
        """{"status":"proved","claim":"the real solutions of x/(x^3 - 2) = x/(x^3 - 2) are exactly the numbers in: (-infinity, (1, 2)); ((1, 2), infinity). Here an interval as an end is the one x in it for which one side has no value. An x for which one side has no value is no solution"}""")]
    [InlineData("""{"left": "1/x", "relation": "<=", "right": "1", "solution": ["(-infinity, 0]", "[1, infinity)"]}""",
        """{"status":"refuted","reason":"for x = 0 a side has no value, and this x is in the set","claim":"the real solutions of 1/x <= 1 are exactly the numbers in: (-infinity, 0]; [1, infinity). An x for which one side has no value is no solution"}""")]
    [InlineData("""{"left": "(x - 1)^2", "relation": "<=", "right": "0", "solution": ["1"]}""",
        """{"status":"proved","claim":"the real solutions of x^2 - 2*x + 1 <= 0 are exactly the numbers in: {1}"}""")]
    [InlineData("""{"left": "x^2", "relation": "<", "right": "0", "solution": []}""",
        """{"status":"proved","claim":"x^2 < 0 has no real solutions"}""")]
    [InlineData("""{"left": "x^3", "relation": ">", "right": "2", "solution": ["((2, 3), infinity)"]}""",
        """{"status":"unknown","reason":"(2, 3) as an end has to hold exactly one x for which the two sides are equal or one has no value, and it holds 0","claim":"the real solutions of x^3 > 2 are exactly the numbers in: ((2, 3), infinity). Here an interval as an end is the one x in it for which the two sides are equal or one has no value"}""")]
    [InlineData("""{"left": "x", "relation": ">", "right": "2", "solution": ["(3, 2)"]}""",
        """{"status":"unknown","reason":"3 is not below 2","claim":"the real solutions of x > 2 are exactly the numbers in: (3, 2)"}""")]
    [InlineData("""{"left": "x^3", "relation": "=", "right": "2", "solution": ["((1, 2), (1, 2))"]}""",
        """{"status":"unknown","reason":"(1, 2) is not below (1, 2)","claim":"the real solutions of x^3 = 2 are exactly the numbers in: ((1, 2), (1, 2)). Here an interval as an end is the one x in it for which the two sides are equal or one has no value"}""")]
    public void Whole(string request, string answer) => Assert.Equal(answer, Claims.Check(request));

    // ---- for every x

    [Theory]
    [InlineData("x^2 + 1 > 2x - 1")]
    [InlineData("x^2 >= 0")]
    [InlineData("0 >= -(x - 1)^2*(x^2 - 2)^4")]
    [InlineData("x^4 - 4*x^2 + 4 >= 0")]
    [InlineData("x^2 != -1/10^90")]
    [InlineData("1/(x^2 + 1) <= 1")]
    [InlineData("1/x != 0")]
    [InlineData("x^2/x^2 > 0")]
    [InlineData("(x^2 - 1)/(x - 1) != 2")]
    [InlineData("1/(1/x) != 0")]
    [InlineData("1 > 0")]
    [InlineData("0 <= 0")]
    [InlineData("x <= x")]
    [InlineData("(x^2 + 1)/(x - 1)^2 > 0")]
    [InlineData("x^(-2) > 0")]
    [InlineData("3^0 <= x**2 + 1")]
    public void HoldsForEveryX(string claim) => Assert.Equal("proved", ForAll(claim));

    [Theory]
    [InlineData("x^2 > 0", "for x = 0 the two sides are equal")]
    [InlineData("0 < 0", "for x = 0 the two sides are equal")]
    [InlineData("x^2 != 1/9", "for x = -1/3 the two sides are equal")]
    [InlineData("x^4 != 4*x^2 - 4", "for one x in (-2, -1) the two sides are equal")]
    [InlineData("x < x + 1/x", "for x = -1 the left side is larger")]
    [InlineData("x^2 >= 10^(-90)", "for x = 0 the right side is larger")]
    [InlineData("1/x != 0/x", null)]
    [InlineData("0/x != 0", "for x = -1 the two sides are equal")]
    [InlineData("(x - 123456789/1000)^2 > 0", "for x = 123456789/1000 the two sides are equal")]
    [InlineData("((x^2 - 2)*(3*x - 4))^2*(x^2 + x + 1) != 0", "for one x in (-2, -1) the two sides are equal")]
    public void AnExampleIsNamed(string claim, string? reason)
    {
        Assert.Equal(reason, (string?)Answer(claim, new JsonArray("x"), null)["reason"]);
        Assert.Equal(reason is null ? "proved" : "refuted", ForAll(claim));
    }

    // ---- the set of all solutions

    [Theory]
    [InlineData("x^2 != 1", "(-infinity, -1)", "(-1, 1)", "(1, infinity)")]
    [InlineData("x^2 = 1", "-1", "{1}")]
    [InlineData("x^2*(x - 1) >= 0", "0", "[1, infinity)")]
    [InlineData("x^2*(x - 1) > 0", "(1, infinity)")]
    [InlineData("x^2*(x - 1) < 0", "(-infinity, 0)", "(0, 1)")]
    [InlineData("x^2*(x - 1) <= 0", "(-infinity, 1]")]
    [InlineData("x^2 <= 1", "[-1, 1]")]
    [InlineData("x^2 <= 1", "(-1/2, 1]", "[-1, 1/3)", "[-1, -1]")]
    [InlineData("x^2 <= 1", "[(-3, 0), (0, 3)]")]
    [InlineData("2*x^2 < 1", "(-sqrt(1/2), sqrt(1/2))")]
    [InlineData("x < x + 1", All)]
    [InlineData("x < x + 1", "(-inf, 0]", "(0, oo)")]
    [InlineData("x < x + 1", "( - infinity , 1/3 )", "[ (1/2 + 1/7)/3 , + infinity )")]
    [InlineData("x/x = 1", "(-infinity, 0)", "(0, infinity)")]
    [InlineData("(x^2 - 1)/(x - 1) = x + 1", "(-infinity, 1)", "(1, infinity)")]
    [InlineData("1/x < 1", "(-infinity, 0)", "(1, infinity)")]
    [InlineData("1/(1/x) > -1", "(-1, 0)", "(0, infinity)")]
    [InlineData("(x + 1)/(x - 2) <= 3/(x + 4)", "(-4, 2)")]
    [InlineData("x^2 - x < 1", "((1 - sqrt(5))/2, 1/2 + sqrt(5)/2)")]
    [InlineData("x^2 - x < 1", "(1/2 - sqrt(5/4), (1, 2))")]
    [InlineData("x^3 - 3*x + 1 > 0", "((-2, -1), (0, 1))", "((1, 2), infinity)")]
    [InlineData("(x^3 - 2)^2 <= 0", "{(1, 2)}")]
    [InlineData("(x^3 - 2)^2 <= 0", "[(1, 2), (0, 3)]")]
    [InlineData("(x - 1)*(x - 2)*(x - 5) < 0", "(-infinity, 1)", "((1, 5/2), 5)")]
    [InlineData("0 = 1")]
    public void AllSolutions(string claim, params string[] solution) => Assert.Equal("proved", Status(claim, solution));

    [Theory]
    // an end that is open and not closed, or the other way around
    [InlineData("x^2 <= 1", "for x = 1 the two sides are equal, and this x is not in the set", "[-1, 1)")]
    [InlineData("x^2 < 1", "for x = -1 the two sides are equal, and this x is in the set", "[-1, 1)")]
    // one number that is left out, or too much
    [InlineData("x^2*(x - 1) >= 0", "for x = 0 the two sides are equal, and this x is not in the set", "[1, infinity)")]
    [InlineData("x^2*(x - 1) < 0", "for x = 0 the two sides are equal, and this x is in the set", "(-infinity, 1)")]
    [InlineData("x < x + 1", "for x = 1 the right side is larger, and this x is not in the set", "(-infinity, 1)", "(1, infinity)")]
    [InlineData("x < x - 1", "for x = 1/3 the left side is larger, and this x is in the set", "1/3")]
    [InlineData("1/x = 1/x", "for x = 0 a side has no value, and this x is in the set", All)]
    // a gap that is left out, or too much
    [InlineData("x^2 > 1", "for x = -4 the left side is larger, and this x is not in the set", "(1, infinity)")]
    [InlineData("x^2 > 1", "for x = 0 the right side is larger, and this x is in the set", "(-infinity, infinity)")]
    [InlineData("x^2 > 1", "for x = -4 the left side is larger, and this x is not in the set")]
    // ends that are almost right
    [InlineData("x^2 > 2", "for x = 283/200 the left side is larger, and this x is not in the set", "(-infinity, -sqrt(2))", "(1.4151, infinity)")]
    [InlineData("x^2 > 2", "for x = -2 the left side is larger, and this x is not in the set", "(-infinity, 2-sqrt(17))", "(sqrt(2), infinity)")]
    [InlineData("x^2 > 2", "for x = -4 the left side is larger, and this x is not in the set", "(-sqrt(2), sqrt(2))")]
    [InlineData("x^3 > 2", "for one x in (1, 2) the two sides are equal, and this x is in the set", "[(0, 5), infinity)")]
    [InlineData("x > 0", "for x = 1/140739635838976 the left side is larger, and this x is not in the set", "(10^(-10), infinity)")]
    public void NotAllSolutions(string claim, string reason, params string[] solution)
    {
        var answer = Answer(claim, null, solution);
        Assert.Equal("refuted", (string?)answer["status"]);
        Assert.Equal(reason, (string?)answer["reason"]);
    }

    /// <summary>Roots that are 10^(-300) apart: the numbers can be written, as (x - 1)^2 = 10^(-600) in two steps.</summary>
    [Fact]
    public void RootsThatAreVeryClose()
    {
        const string d = "(10^(-100)*10^(-100)*10^(-100))";
        Assert.Equal("proved", Status($"(x - 1)*(x - 1 - {d}) < 0", $"(1, 1 + {d})"));
        Assert.Equal("proved", Status($"(x - 1)*(x - 1 - {d}) >= 0", "(-infinity, 1]", $"[1 + {d}, infinity)"));
        Assert.Equal("refuted", Status($"(x - 1)*(x - 1 - {d}) < 0", $"(1, 1 + 2*{d})"));
        Assert.Equal("refuted", Status($"(x - 1)*(x - 1 - {d}) >= 0", All));
        Assert.Equal("refuted", ForAll($"(x^2 - 2)^2 > {d}"));
        Assert.Equal("proved", ForAll($"(x^2 - 2)^2 > -{d}"));
    }

    // ---- what is not decided or not read

    [Theory]
    [InlineData("(3, 2)")]
    [InlineData("(2, 2)")]
    [InlineData("[2, 2)")]
    [InlineData("(sqrt(5), sqrt(4))")]
    [InlineData("((0, 1), 5)")]
    [InlineData("((0, 3), 5)")]
    [InlineData("{(0, 1)}")]
    public void AnEndHasToBeOneNumber(string piece) => Assert.Equal("unknown", Status("(x - 1)*(x - 2)*(x - 5) < 0", "(-infinity, 1)", piece));

    [Theory]
    [InlineData("(1, 2) U (3, 4)")]
    [InlineData("(1, 2")]
    [InlineData("1, 2")]
    [InlineData("(1, 2, 3)")]
    [InlineData("((2, 1), 3)")]
    [InlineData("((1, 1), 3)")]
    [InlineData("([1, 2], 3)")]
    [InlineData("((1, sqrt(2)), 3)")]
    [InlineData("[-infinity, 1)")]
    [InlineData("(1, infinity]")]
    [InlineData("(infinity, 1)")]
    [InlineData("(1, -infinity)")]
    [InlineData("infinity")]
    [InlineData("(1, )")]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("{1, 2}")]
    [InlineData("(1, i)")]
    [InlineData("(1, x)")]
    [InlineData("x > 2")]
    [InlineData("(0, sqrt(2) + sqrt(3))")]
    public void NotAPiece(string piece) => Assert.Equal("declined", Status("x > 2", piece));

    [Theory]
    [InlineData("""{"left": "x", "relation": ">", "right": "2", "solution": "(2, infinity)"}""")]
    [InlineData("""{"left": "x", "relation": ">", "right": "2", "solution": null}""")]
    [InlineData("""{"left": "x", "relation": ">", "right": "2", "solution": [2]}""")]
    [InlineData("""{"left": "x", "relation": ">", "right": "2", "for_all": "x", "solution": []}""")]
    [InlineData("""{"left": "x", "relation": ">", "right": "2", "for_all": ["x", "a"]}""")]
    [InlineData("""{"left": "x", "relation": ">", "right": "2", "for_all": ["a"]}""")]
    [InlineData("""{"left": "x", "relation": ">", "right": "2", "solution": [], "if": []}""")]
    [InlineData("""{"left": "x", "relation": "=>", "right": "2", "solution": []}""")]
    [InlineData("""{"left": "x", "right": "2", "solution": []}""")]
    [InlineData("""{"relation": ">", "right": "2", "solution": []}""")]
    [InlineData("""{"left": "a*x", "relation": ">", "right": "2", "solution": []}""")]
    [InlineData("""{"left": "sin(x)", "relation": "<=", "right": "1", "for_all": "x"}""")]
    [InlineData("""{"left": "sqrt(x)", "relation": ">=", "right": "0", "for_all": "x"}""")]
    [InlineData("""{"left": "x", "relation": "<", "right": "pi", "solution": []}""")]
    [InlineData("""{"left": "x^0", "relation": ">", "right": "0", "for_all": "x"}""")]
    [InlineData("""{"left": "(1/x)^0", "relation": ">", "right": "0", "for_all": "x"}""")]
    [InlineData("""{"left": "(x - x)^0", "relation": ">", "right": "0", "for_all": "x"}""")]
    [InlineData("""{"left": "1/(x - x)", "relation": ">", "right": "0", "for_all": "x"}""")]
    [InlineData("""{"left": "x^(1/2)", "relation": ">", "right": "0", "for_all": "x"}""")]
    [InlineData("""{"left": "x^60*x^60", "relation": ">", "right": "0", "for_all": "x"}""")]
    [InlineData("""{"left": "1/x^60/x^60", "relation": ">", "right": "0", "for_all": "x"}""")]
    public void NotRead(string request) => Assert.Equal("declined", (string?)JsonNode.Parse(Claims.Check(request))!["status"]);

    [Fact]
    public void NotTooManyPieces()
    {
        Assert.Equal("proved", Status("x = x", [All, .. Enumerable.Repeat("1", 100)]));
        Assert.Equal("declined", Status("x = x", [All, .. Enumerable.Repeat("1", 101)]));
    }

    /// <summary>Such requests are not decided. Without the limits they take from some ten seconds to hours.</summary>
    [Theory]
    [InlineData("(1038916405*x^50 - 403357165*x^49 - 1058215965)*(x^50 - 71753377*x^47 - 1)*(x + 1/1234567891) > 0", null)]
    [InlineData("x^80 != (10^3*x - 1)^2", null)]
    [InlineData("x^30 != (10^30*x - 1)^2", null)]
    [InlineData("x^100 > 2", 1000)]
    public void NotTooMuchWork(string claim, int? digits)
    {
        var end = digits is { } d ? $"((1.{new string('0', d)}1, 1.1), infinity)" : All;
        Assert.Contains(Status(claim, end), new[] { "unknown", "declined" });
    }

    [Fact]
    public void NotTooLongToRead()
        => Assert.Equal("reading this would take too long", (string?)Answer($"{string.Join("+", Enumerable.Repeat("(7x+1/3)^100", 150))} > 0", "x", null)["reason"]);

    // ---- the parts

    private static readonly Polynomial X = new(0, 1);
    private static Polynomial P(params Rational[] fromTheConstantUp) => new(fromTheConstantUp);

    [Theory]
    [InlineData("1/x + 1/(x - 1)", 0, 1)]
    [InlineData("1/x - 1/(x - 1)", 0, 1)]
    [InlineData("1/x*(x/(x - 1))", 0, 1)]
    [InlineData("1/x/(1/(x - 1))", 0, 1)]
    [InlineData("1/x/((x - 2)/(x - 1))", 0, 1, 2)]
    [InlineData("x/(x/2)", 0)]
    [InlineData("(x - x)/(x - 3)", 3)]
    [InlineData("1/(1/(1/x))", 0)]
    public void AQuotientHasNoValueForThese(string text, params int[] without)
    {
        var pieces = without.Select(x => $"{x}").Prepend("-infinity").Zip(without.Select(x => $"{x}").Append("infinity"), (a, b) => $"({a}, {b})").ToArray();
        Assert.Equal("proved", Status($"{text} = {text}", pieces));
        for (var x = -1; x < 4; x++)
            if (!without.Contains(x))
            {
                // The value for x is the one that is worked out with x in its place.
                var value = JsonNode.Parse(Claims.Check(JsonSerializer.Serialize(new { left = text.Replace("x", $"({x})"), relation = "<", right = "100" })))!;
                Assert.Equal("proved", (string?)value["status"]);
            }
    }

    [Fact]
    public void ValuesOfQuotients()
    {
        PolynomialQuotient a = new(P(1, 2), P(-3, 1)), b = new(P(0, 5, 1), P(2, 0, 7));
        foreach (var x in new Rational[] { 1, -2, new(1, 3), 10 })
        {
            Rational A = Of(a), B = Of(b);
            Assert.Equal(A + B, Of(a + b));
            Assert.Equal(A - B, Of(a - b));
            Assert.Equal(A * B, Of(a * b));
            Assert.Equal(A / B, Of(a / b));
            Rational Of(PolynomialQuotient q) => q.P.At(x) / q.Q.At(x);
        }
        Assert.Throws<DivideByZeroException>(() => a / (b - b));
        Assert.Equal("2*x + 1", $"{new PolynomialQuotient(P(3, 6), P(1)) / new PolynomialQuotient(P(3), P(1))}");
    }

    [Fact]
    public void SimpleRoots()
    {
        // 3 (x - 1)^4 (x^2 - 2)^2 (x + 5), up to a constant
        var p = P(3) * P(-1, 1) * P(-1, 1) * P(-1, 1) * P(-1, 1) * P(-2, 0, 1) * P(-2, 0, 1) * P(5, 1);
        var simple = p.WithSimpleRoots();
        var expected = P(-1, 1) * P(-2, 0, 1) * P(5, 1);
        Assert.Equal(expected.Degree, simple.Degree);
        Assert.All(new Rational[] { 0, 2, 3, new(1, 2), 7 }, x => Assert.Equal(expected.At(x) / expected.At(-1), simple.At(x) / simple.At(-1)));
        Assert.Equal(0, P(7).WithSimpleRoots().Degree);
    }

    /// <summary>All roots of (x - 1)(x - 2)...(x - n), of x^n - 2 and of some polynomials whose middle of the first interval is a root.</summary>
    [Fact]
    public void Separated()
    {
        var product = P(1);
        for (var n = 1; n < 25; n++)
        {
            product *= P(-n, 1);
            Check(product, n);
            Check(product * X, n + 1);
            Check(P([-2, .. new Rational[n - 1], 1]), n % 2 == 0 ? 2 : 1);
        }
        Check(P(-4, 0, 1) * P(new(1, BigInteger.Pow(10, 60)), 1) * X, 4);

        static void Check(Polynomial p, int roots)
        {
            var s = Separation.Of(p)!;
            Assert.Equal(roots + 1, s.Count);
            for (var k = 1; k <= roots; k++) Assert.Equal(1, p.CountDifferentRealRoots(s[k - 1], s[k]));
        }
    }

    [Fact]
    public void AnEndIsReal() => Assert.Throws<ArgumentException>(() => End.At(QuadraticNumber.Plus(1, -2)));

    /// <summary>What the search finds is not trusted, so each hypothesis about it is checked. Here it is about x (x - 1)(x^2 - 2).</summary>
    [Theory]
    [InlineData(true, -20, -5, 5, 12, 20)]
    [InlineData(true, -15, -14, 1, 14, 15)]
    // the roots are -14.1, 0, 10 and 14.1 tenths
    [InlineData(false, -20, -5, 5, 12)]
    [InlineData(false, -20, -5, 5)]
    [InlineData(false, -20, -5, 5, 12, 20, 14)]
    [InlineData(false, 20, 12, 5, -5, -20)]
    [InlineData(false, -20, 5, -5, 12, 20)]
    [InlineData(false, -20, -5, 5, 12, 13)]
    [InlineData(false, -20, -5, 0, 12, 20)]
    [InlineData(false, -20, -20, 5, 12, 20)]
    [InlineData(false)]
    public void AllRootsAreSeparated(bool expected, params int[] tenths)
        => Assert.Equal(expected, Inequality.Separates([.. tenths.Select(x => new Rational(x, 10))], X * P(-1, 1) * P(-2, 0, 1)));

    [Theory]
    [InlineData(1, 3)]
    [InlineData(-22, 7)]
    [InlineData(123456, 1000)]
    [InlineData(5, 1)]
    [InlineData(0, 1)]
    public void AFractionIsFound(int above, int below)
    {
        var root = new Rational(above, below);
        Assert.Equal((root, root), Separation.Near(-1000, 1001, new Polynomial(-root, 1)));
        Assert.Equal((root, root), Separation.Near(root - 1, root + new Rational(1, 1000), new Polynomial(-root, 1)));
    }

    // The fraction with the smallest denominator, by asking each denominator.
    [Fact] public void TheSimplestFractionIsFound()
    {
        for (var (d, k) = (1, 0); k < 2000; k++, d = k % 40 + 1)
        {
            Rational a = new(k * 7919 % 1009 - 500, d), b = a + new Rational(1, k * 31 % 97 + 1);
            var least = Enumerable.Range(1, 200).Select(q => new Rational(Enclosure.Floor(a * q) + 1, q)).First(x => (b - x).Sign > 0);
            var root = Separation.Near(a, b, new Polynomial(-least, 1));
            Assert.Equal((least, least), root);
        }
    }

    // The three roots are fractions next to the golden ratio. To find a short fraction between them takes 600 steps.
    [Fact] public void OnASmallStack()
    {
        var x = new BigInteger[604];
        (x[0], x[1]) = (1, 1);
        for (var k = 2; k < x.Length; k++) x[k] = x[k - 1] + x[k - 2];
        string Root(int k) => $"{x[k + 1]}/{x[k]}";
        var status = "";
        var thread = new Thread(() => status = Status($"(x - {Root(600)})*(x - {Root(601)})*(x - {Root(602)}) = 0", Root(600), Root(601)), 1 << 18);
        thread.Start();
        thread.Join();
        Assert.Equal("refuted", status);
    }
}
