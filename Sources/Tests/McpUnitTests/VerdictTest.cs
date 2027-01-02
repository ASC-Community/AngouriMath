//
// Copyright (c) 2019-2027 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace AngouriMath.Mcp.Tests;

/// <summary>
/// A verdict says what was shown. "Equal" is an exact result with its conditions named, "not equal"
/// comes with a point, and everything else is neither.
/// </summary>
public sealed class VerdictTest
{
    private static JsonObject Ask(string tool, object arguments) => Mcp.Call(tool, JsonSerializer.Serialize(arguments));

    private static JsonObject Verify(string left, string right) => Ask("am_verify_equal", new { left, right });

    private const int AnHour = 3_600_000;

    /// <summary>An answer where every check after it is given this long, whatever the machine.</summary>
    private static JsonObject WithForEachCheck(int milliseconds, Func<JsonObject> ask)
    {
        Guard.MillisecondsForACheck.Value = milliseconds;
        try { return ask(); }
        finally { Guard.MillisecondsForACheck.Value = null; }
    }

    private static string[] Listed(JsonNode? array) => [.. array!.AsArray().Select(item => item!.ToString())];

    // Each differs on a part of the real line, or by less than a tolerance.
    [Theory]
    [InlineData("abs(x - 10)", "10 - x")]
    [InlineData("sqrt(x^2)", "x")]
    [InlineData("sgn(x - 100)", "-1")]
    [InlineData("ln(x^2)", "2 * ln(x)")]
    [InlineData("arctan(x) + arctan(1 / x)", "pi / 2")]
    [InlineData("sqrt(x * y)", "sqrt(x) * sqrt(y)")]
    [InlineData("piecewise(x provided x > 50, 0 provided x <= 50)", "0")]
    [InlineData("floor(x) + floor(-x)", "-1")]
    [InlineData("x", "x + 1 / 10^30")]
    [InlineData("sin(x)", "sin(x) + 10^(-40)")]
    [InlineData("e^(pi * sqrt(163))", "262537412640768744")]
    [InlineData("e^(-10^7 * x)", "0")]
    [InlineData("e^(floor(x) + x * sgn(x))", "e^(floor(x) + x)")]
    [InlineData("sgn(floor(arctan(1 / (150/7 + 2 * x))))", "sgn(floor(pi / 2 - arctan(150/7 + 2 * x)))")]
    [InlineData("arcsin(sin(x / 1000)) + 3 * x^3", "x / 1000 + 3 * x^3")]
    public void UnequalIsSaidWithAPoint(string left, string right)
    {
        var answer = Verify(left, right);
        Assert.Equal("solved", answer.Field("status"));
        Assert.Equal("not_equal", answer.Field("verdict"));
        Assert.False((bool?)answer["equal"]);
        Assert.NotNull(answer["witness"]);
        Assert.NotEqual("0", answer["values_at_witness"]!.AsObject().Field("difference"));
    }

    [Fact]
    public void RationalNumbersAreComparedExactly() =>
        Assert.Equal("-1/1000000000000000000000000000000", Verify("x", "x + 1 / 10^30")["values_at_witness"]!.AsObject().Field("difference"));

    [Theory]
    [InlineData("x / x", "1", "not x = 0")]
    [InlineData("(x^2 - 1) / (x - 1)", "x + 1", "not x = 1")]
    [InlineData("x provided x > 5", "x", "x > 5")]
    public void EqualNamesItsCondition(string left, string right, string condition)
    {
        foreach (var answer in new[] { Verify(left, right), Verify(right, left) })
        {
            Assert.True((bool?)answer["equal"]);
            Assert.Equal("equal_under_conditions", answer.Field("verdict"));
            Assert.Contains(condition, Listed(answer["conditions"]));
        }
    }

    // The condition is the same on both sides, or there is none.
    [Theory]
    [InlineData("(x + 1)^2", "x^2 + 2 * x + 1")]
    [InlineData("1 / x + 1 / x", "2 / x")]
    [InlineData("sin(x)^2 + cos(x)^2", "1")]
    public void EqualWithoutAConditionNamesNone(string left, string right)
    {
        var answer = Verify(left, right);
        Assert.True((bool?)answer["equal"]);
        Assert.Equal("equal", answer.Field("verdict"));
        Assert.Empty(answer["conditions"]!.AsArray());
    }

    // True over the reals, and the library does not simplify the difference to 0.
    [Theory]
    [InlineData("sqrt(x^2)", "abs(x)")]
    [InlineData("erf(x) + erfc(x)", "1")]
    public void AgreementAtPointsIsNotCalledEqual(string left, string right)
    {
        var answer = Verify(left, right);
        Assert.Equal("inconclusive", answer.Field("status"));
        Assert.Equal("no_difference_found", answer.Field("verdict"));
        Assert.Null(answer["equal"]);
        Assert.True((int?)answer["points_agreeing"] >= 20);
        Assert.Contains("NOT a proof", answer.Field("note"));
    }

    [Theory]
    [InlineData("1 / 0", "1 / 0")]
    [InlineData("x provided x > 5", "x provided x < 3")]
    public void NothingIsSaidWhereBothNeverHaveAValue(string left, string right)
    {
        var answer = Verify(left, right);
        Assert.Equal("unknown", answer.Field("verdict"));
        Assert.Null(answer["equal"]);
    }

    // (-8)^(1/3) is -2 in this library, and one of its two evaluators takes the complex root when
    // the exponent is written as a sum.
    [Theory]
    [InlineData("am_verify_equal")]
    [InlineData("am_are_equal")]
    public void ARealOddRootIsNotCalledUnequalToItsValue(string tool) =>
        Assert.NotEqual(false, (bool?)Ask(tool, new { left = "(-8)^(2/3 - 1/3)", right = "-2" })["equal"]);

    [Theory]
    [InlineData("sqrt(x^2)", "x")]
    [InlineData("abs(x - 10)", "10 - x")]
    public void AStepThatHoldsOnlyInARegionIsNotSound(string from, string to)
    {
        var answer = Ask("am_check_steps", new { steps = new[] { from, to } });
        Assert.False((bool?)answer["all_steps_valid"]);
        Assert.Equal(1, (int?)answer["first_invalid_step"]);
        Assert.NotNull(answer["steps"]![0]!["witness"]);
    }

    [Fact]
    public void AStepNamesTheConditionItNeeds()
    {
        var dropped = Ask("am_check_steps", new { steps = new[] { "x provided x > 5", "x" } });
        Assert.True((bool?)dropped["all_steps_valid"]);
        Assert.Contains("x > 5", Listed(dropped["conditions"]));
        Assert.Null(dropped["steps"]![0]!["conditions_added_by_the_step"]);

        // The other way round the step loses the values up to 5.
        var added = Ask("am_check_steps", new { steps = new[] { "x", "x provided x > 5" } });
        Assert.Contains("x > 5", Listed(added["conditions"]));
        Assert.Contains("x > 5", Listed(added["steps"]![0]!["conditions_added_by_the_step"]));
    }

    [Fact]
    public void AStepThatIsNotShownIsListed()
    {
        var answer = Ask("am_check_steps", new { steps = new[] { "2 * sqrt(x^2)", "sqrt(x^2) + sqrt(x^2)", "sqrt(x^2) + abs(x)" } });
        Assert.Equal("inconclusive", answer.Field("status"));
        Assert.Null(answer["all_steps_valid"]);
        Assert.Null(answer["first_invalid_step"]);
        Assert.Equal(["2"], Listed(answer["unproved_steps"]));
    }

    [Fact]
    public void AProofOfEqualityNamesWhereItHolds()
    {
        var answer = Ask("am_are_equal", new { left = "1 / (1 / x)", right = "x", weakest = "sound_under_assumptions" });
        Assert.Equal("equal", answer.Field("verdict"));
        Assert.Equal(["not x = 0"], Listed(answer["conditions"]));
    }

    [Fact]
    public void ASideWithoutAValueIsNotProvedEqual() =>
        Assert.Equal("unknown", Ask("am_are_equal",
            new { left = "x / 0", right = "x / 0 + 1", weakest = "sound_under_assumptions" }).Field("verdict"));

    [Theory]
    [InlineData("e^(a * x)", "not a = 0")]
    [InlineData("x^n", "not n = -1")]
    public void AnAntiderivativeNamesWhatItAsksOfTheOtherVariables(string expression, string condition)
    {
        var answer = WithForEachCheck(AnHour, () => Ask("am_integrate", new { expression, variable = "x" }));
        Assert.True((bool?)answer["verified"]);
        Assert.Equal("proved", answer.Field("verification"));
        Assert.Contains(condition, Listed(answer["conditions"]));
    }

    [Fact]
    public void AnAntiderivativeThatWasOnlySampledIsSaidToBe()
    {
        var answer = Ask("am_integrate", new { expression = "sqrt(x^4)", variable = "x" });
        Assert.True((bool?)answer["verified"]);
        Assert.Equal("no_difference_found", answer.Field("verification"));
        Assert.Contains("not a proof", answer.Field("verification_method"));
    }

    [Fact]
    public void AnAntiderivativeIsGivenWithoutTimeToCheckIt()
    {
        var answer = WithForEachCheck(0, () => Ask("am_integrate", new { expression = "1 / (2 + cos(x))", variable = "x", from = "0", to = "2 * pi" }));
        Assert.Equal("solved", answer.Field("status"));
        Assert.Contains("arctan", answer.Field("result"));
        Assert.Equal("2/3 * sqrt(3) * pi", answer.Field("definite_value"));
        Assert.Null(answer["verified"]);
        Assert.Equal("none", answer.Field("verification"));
        Assert.Contains("in the time for it", answer.Field("verification_method"));
    }

    // To simplify the difference takes longer than there is for the whole question. Its size says so, and no clock.
    [Fact]
    public void ALargeAntiderivativeIsSampledAndNotProved()
    {
        var answer = WithForEachCheck(AnHour, () => Ask("am_integrate", new { expression = "1 / (1 + x^8)", variable = "x" }));
        Assert.Equal("solved", answer.Field("status"));
        Assert.Equal("no_difference_found", answer.Field("verification"));
    }

    [Theory]
    [InlineData("(x + 1)^2", "x^2 + 2 * x + 1")]
    [InlineData("x", "x + 1")]
    public void AComparisonWithoutTimeShowsNothing(string left, string right)
    {
        var verified = WithForEachCheck(0, () => Verify(left, right));
        Assert.Equal("unknown", verified.Field("verdict"));
        Assert.Null(verified["equal"]);

        var steps = WithForEachCheck(0, () => Ask("am_check_steps", new { steps = new[] { left, right } }));
        Assert.Null(steps["all_steps_valid"]);
        Assert.Equal(["1"], Listed(steps["unproved_steps"]));
    }

    [Fact]
    public void WhatWasFoundIsGivenWithoutTimeForWhatIsSaidBesideIt()
    {
        var equal = WithForEachCheck(0, () => Ask("am_are_equal", new { left = "x + x", right = "2 * x" }));
        Assert.Equal("equal", equal.Field("verdict"));
        Assert.Contains("not worked out", equal.Field("note"));

        Assert.Equal("not_equal", WithForEachCheck(0, () => Ask("am_are_equal", new { left = "x", right = "2 * x" })).Field("verdict"));

        var solved = WithForEachCheck(0, () => Ask("am_solve", new { constraints = new[] { "sin(x) = x" }, variable = "x" }));
        Assert.Equal("solved", solved.Field("status"));
        Assert.NotEmpty(solved["solutions"]!.AsArray());

        var domain = WithForEachCheck(0, () => Ask("am_domain_check", new { expression = "ln(x) / (x - 7)" }));
        Assert.Equal("solved", domain.Field("status"));
        Assert.NotEmpty(domain["hazards"]!.AsArray());
        Assert.Null(domain["real_where"]);
        Assert.Contains("not worked out", domain.Field("conditions_note"));
        Assert.Contains("nothing is said", domain.Field("reality_note"));
    }

    [Theory]
    [InlineData("abs(x - 10) = 10 - x")]
    [InlineData("gamma(x) = 5")]
    public void AnEquationLeftAsItWasIsNotSolved(string equation)
    {
        var answer = Ask("am_solve", new { constraints = new[] { equation }, variable = "x" });
        Assert.Equal("declined", answer.Field("status"));
        Assert.Contains("Not solved", answer.Field("note"));
    }

    [Theory]
    [InlineData("x^2 > 4")]
    [InlineData("x / x = 1")]
    [InlineData("x^5 - x - 1 = 0")]
    [InlineData("sin(x) = 1 / 2")]
    [InlineData("x^2 = a^2")]
    public void AnAnsweredEquationIsStillSolved(string equation) =>
        Assert.Equal("solved", Ask("am_solve", new { constraints = new[] { equation }, variable = "x" }).Field("status"));

    // sin(x) = x has infinitely many complex solutions, and a search finds a few.
    [Fact]
    public void SolutionsFromASearchAreNotCalledAllOfThem()
    {
        Assert.Contains("can miss some", Ask("am_solve", new { constraints = new[] { "sin(x) = x" }, variable = "x" }).Field("note"));
        Assert.Null(Ask("am_solve", new { constraints = new[] { "x^5 - x - 1 = 0" }, variable = "x" })["note"]);
    }

    [Fact]
    public void DomainCheckLooksWhereTheExpressionStopsBeingReal()
    {
        var root = Ask("am_domain_check", new { expression = "sqrt(10 - x)" });
        Assert.NotEmpty(root["not_real_at"]!.AsArray());
        Assert.Equal(["10 - x >= 0"], Listed(root["real_where"]));

        var quotient = Ask("am_domain_check", new { expression = "1 / (x - 7)" });
        Assert.Equal(["x = 7"], Listed(quotient["undefined_at"]));
        Assert.Equal(["not x = 7"], Listed(quotient["conditions"]));

        // With every variable at the same value, the difference of two was always 0.
        Assert.NotEmpty(Ask("am_domain_check", new { expression = "sqrt(x - y)" })["not_real_at"]!.AsArray());
    }

    [Fact]
    public void DomainCheckSaysWhatACubeRootIs()
    {
        Assert.Equal("-2", Ask("am_evaluate", new { expression = "(-8)^(1/3)" }).Field("result"));
        var risk = Ask("am_domain_check", new { expression = "x^(1/3)" })["hazards"]![0]!.AsObject().Field("risk");
        Assert.Contains("(-8)^(1/3) is -2", risk);
    }

    [Fact]
    public void CompareNumericGivesNoRelativeErrorToAReferenceOfZero()
    {
        var answer = Ask("am_compare_numeric", new { reference = "0", approximation = "x", variable = "x", from = 0, to = 1, samples = 5 });
        Assert.Null(answer["max_relative_error"]);
        Assert.Equal(4, (int?)answer["samples_without_relative_error"]);
        Assert.Equal(1.0, (double?)answer["max_absolute_error"]);
    }

    [Fact]
    public void TheServerDoesNotClaimMoreThanItChecks()
    {
        var texts = Mcp.Request("initialize")["instructions"]!.ToString()
            + Mcp.Request("tools/list").ToJsonString()
            + Mcp.Request("resources/read", """{"uri":"angourimath://reliability"}""").ToJsonString();
        Assert.DoesNotContain("machine-checked", texts);
        Assert.DoesNotContain("ALWAYS verified", texts);
        Assert.DoesNotContain("Every root is checked", texts);
    }
}
