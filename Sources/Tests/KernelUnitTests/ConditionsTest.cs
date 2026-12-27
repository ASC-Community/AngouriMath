//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json.Nodes;
using AngouriMath.Kernel;
using AngouriMath.Kernel.Json;
using Xunit;
using static AngouriMath.Kernel.Term;

namespace AngouriMath.KernelTests;

/// <summary>Claims for every x with conditions, such as "if": ["a > 0", "c = 0"].</summary>
public class ConditionsTest
{
    private static readonly Term x = X, a = Letter('a'), c = Letter('c');

    // The conditions are separated by ;
    private static JsonNode Ask(string first, string left, string second, string right, string conditions)
    {
        var request = new JsonObject { [first] = left, [second] = right, ["for_all"] = new JsonArray("x", "a", "b", "c"), ["if"] = new JsonArray([.. conditions.Split(';').Select(one => (JsonNode)one.Trim())]) };
        if (first == "left") request["relation"] = "=";
        return JsonNode.Parse(Claims.Check(request.ToJsonString()))!;
    }

    private static JsonNode Equal(string left, string right, string conditions) => Ask("left", left, "right", right, conditions);
    private static JsonNode Antiderivative(string F, string f, string conditions) => Ask("antiderivative", F, "of", f, conditions);
    private static string Status(JsonNode answer) => (string)answer["status"]!;
    private static string Reason(JsonNode answer) => (string)answer["reason"]!;
    private static string Claim(JsonNode answer) => (string)answer["claim"]!;

    // ---- signs

    [Theory]
    [InlineData("sqrt(x^2)", "x", "x > 0")]
    [InlineData("sqrt(x^2)", "x", "0 < x")]
    [InlineData("sqrt(x^2)", "x", "x >= 0")]
    [InlineData("sqrt(x^2)", "x", "0 <= x")]
    [InlineData("sqrt(x^2)", "-x", "x < 0")]
    [InlineData("sqrt(x^2)", "-x", "0 > x")]
    [InlineData("sqrt(x^2)", "-x", "x <= 0")]
    [InlineData("sqrt(x^2)", "-x", "0 >= x")]
    [InlineData("sqrt(a^2*x^2)", "a*x", "a*x > 0")]
    [InlineData("sqrt(a*x)", "sqrt(a)*sqrt(x)", "a > 0; x >= 0")]
    [InlineData("sqrt(a^2 - 2*a*b + b^2)", "a - b", "a > b")]
    [InlineData("sqrt(a^2 - 2*a*b + b^2)", "b - a", "a <= b")]
    [InlineData("sqrt(1 - cos(x)^2)", "sin(x)", "sin(x) >= 0")]
    [InlineData("ln(a*x)", "ln(a) + ln(x) + 0*sqrt(a)", "a > 0")]
    [InlineData("abs(x - a)", "a - x", "x < a")]
    // A number that is above 1 is above 0.
    [InlineData("sqrt(x^2)", "x", "x > 1")]
    [InlineData("sqrt(x^2)", "x", "x >= 1/2; x != 3")]
    [InlineData("sqrt(x^2)", "x", "2 < x; x < 3")]
    [InlineData("sqrt(x^2)", "-x", "x < -1")]
    [InlineData("sqrt(x^2)", "-x", "-pi >= x")]
    [InlineData("abs(x - 2)", "2 - x", "19/10 < x; x < 2")]
    // a and x have the same sign.
    [InlineData("abs(a)*x", "a*abs(x)", "a*b > 0; x*b > 0")]
    // More than is needed.
    [InlineData("x + a", "a + x", "a > 0; b != 0; c >= 2")]
    public void Proved(string left, string right, string conditions)
    {
        Assert.Equal("proved", Status(Equal(left, right, conditions)));
        Assert.Equal("proved", Status(Equal(right, left, conditions)));
        Assert.Equal("refuted", Status(Equal(left, $"({right})*(1 + 10^(-60)) + 10^(-90)", conditions)));
    }

    // Each condition just misses.
    [Theory]
    [InlineData("sqrt(x^2)", "x", "x > -1", "for x = -1/2 the left side is larger")]
    [InlineData("sqrt(x^2)", "x", "x != 0", "for x = -2 the left side is larger")]
    [InlineData("sqrt(x^2)", "x", "x < 1; x >= -10^(-9)", null)]
    [InlineData("sqrt(x^2)", "x", "x < 0", "for x = -4/3 the left side is larger")]
    [InlineData("sqrt(x^2)", "x", "x <= 0", "for x = -4/3 the left side is larger")]
    [InlineData("sqrt(a^2*x^2)", "a*x", "a > 0", null)]
    [InlineData("abs(a)", "a", "a*b > 0; b != 0", null)]
    // For b = 0 the letter a can be below 0.
    [InlineData("abs(a)", "a", "a*b >= 0; b >= 0", null)]
    public void NotProved(string left, string right, string conditions, string? reason)
    {
        var answer = Equal(left, right, conditions);
        Assert.NotEqual("proved", Status(answer));
        if (reason is not null) Assert.Equal(reason, Reason(answer).Replace(", a = 2, b = 3, c = 5", ""));
    }

    // A condition can have a letter in it, or a factor, and say nothing about it. All but the last two are false for x = -17 only, which is not tried.
    [Theory]
    [InlineData("0*x*(x+17) >= 0; x*(x+17)^2 >= 0")]
    [InlineData("0 <= 0*x*(x+17); x*(x+17)^2 >= 0")]
    [InlineData("-0*x*(x+17) >= 0; x*(x+17)^2 >= 0")]
    [InlineData("(x-x)*x*(x+17) >= 0; x*(x+17)^2 >= 0")]
    [InlineData("x*(x+17) >= x*(x+17); x*(x+17)^2 >= 0")]
    [InlineData("(sin(x)^2+cos(x)^2-1)*x*(x+17) >= 0; x*(x+17)^2 >= 0")]
    [InlineData("sqrt(0*x*(x+17)) >= 0; x*(x+17)^2 >= 0")]
    [InlineData("c = 0; c*x*(x+17) >= 0; x*(x+17)^2 >= 0")]
    [InlineData("x*(x+17)^2 >= 0")]
    [InlineData("0 >= 0", "refuted")]
    [InlineData("0*x >= 0; sqrt(0*x) >= 0", "refuted")]
    public void NothingIsSaid(string conditions, string status = "unknown") => Assert.Equal(status, Status(Equal("abs(x)", "x", conditions)));

    // The sign of u is needed for a whole power too, if it is odd: |u|^3 is u^3 for u at least 0 only.
    [Theory]
    [InlineData("a", 3)]
    [InlineData("x + a", 3)]
    [InlineData("a", 5)]
    [InlineData("1/a", 3)]
    public void OddPowers(string u, int c)
    {
        foreach (var condition in new[] { $"{u} > 0", $"{u} >= 0" }) Assert.Equal("proved", Status(Equal($"abs({u})^{c}", $"({u})^{c}", condition)));
        foreach (var condition in new[] { $"{u} < 0", $"0 >= {u}" }) Assert.Equal("proved", Status(Equal($"abs({u})^{c}", $"-({u})^{c}", condition)));
        foreach (var condition in new[] { $"{u} != 0", $"{u} >= -10^(-100)", $"-({u})^2 <= 0", $"{u} < 0" }) Assert.NotEqual("proved", Status(Equal($"abs({u})^{c}", $"({u})^{c}", condition)));
        Assert.Equal("proved", Status(Equal($"abs({u})^{c + 1}", $"({u})^{c + 1}", $"{u} != 0")));
    }

    // The same for terms that are 0, in the claim itself.
    [Theory]
    [InlineData("0*sqrt(0*x*(x+17))")]
    [InlineData("0*sqrt((x-x)*x*(x+17))")]
    [InlineData("0*sqrt(0*x*(x+17)) + 0*sqrt(0*x)")]
    [InlineData("0*sqrt(0*x*(x+17)) + 0*sqrt(x*(x+17)^2)", "x + 17 >= 0")]
    [InlineData("0*sqrt(0*x*(x+17)) + 0*sqrt(x*(x+17)^2)", "0 >= 0")]
    [InlineData("0*sqrt(sqrt(0)*x*(x+17)) + 0*sqrt(x*(x+17)^2)")]
    [InlineData("0*sqrt(sqrt(sin(x)^2+cos(x)^2-1)*x*(x+17)) + 0*sqrt(x*(x+17)^2)")]
    public void Terms0SayNothing(string term, string condition = "x*(x+17)^2 >= 0") => Assert.Equal("unknown", Status(Equal($"{term} + abs(x)", "x", condition)));

    // ---- the algebra by itself, as a false claim is nearly always refuted before the algebra is asked

    public static readonly TheoryData<string, Term, TermCondition> NotZero = new()
    {
        { "x can be below 0", Sqrt(x * x) - x, new(x, "!=", 0) },
        { "x can be -1/2", Sqrt(x * x) - x, new(x, ">", -1) },
        { "x can be -1/2, with >=", Sqrt(x * x) - x, new(x, ">=", -1) },
        { "x can be 1/2", Sqrt(x * x) + x, new(x, "<", 1) },
        { "x is above 0, not below", Sqrt(x * x) + x, new(x, ">", 0) },
        { "x is below 0, not above", Sqrt(x * x) - x, new(x, "<", 0) },
        { "x is at most 0", Sqrt(x * x) - x, new(x, "<=", 0) },
        { "x is at least 0", Sqrt(x * x) + x, new(0, "<=", x) },
        { "a number above 1 is not above 2", Sqrt((x - 2) * (x - 2)) - (x - 2), new(x, ">", 1) },
        { "a is above x, not above 0", Sqrt(a * a) - a, new(a, ">", x) },
        { "a value says nothing about its sign", Sqrt(a * a) - a, new(c, "=", a) },
        { "|x|^3 is not x^3 for each x", Exp(3 * Ln(x * x) / 2) - x * x * x, new(a, ">", 0) },
        { "|x|^5 is not x^5 for each x", Exp(5 * Ln(x * x) / 2) - x * x * x * x * x, new(a, ">=", 0) },
        { "|x| is not x for each x", Exp(Ln(x * x) / 2) - x, new(a, ">", 0) },
    };

    [Theory]
    [MemberData(nameof(NotZero))]
    public void IsNotZero(string why, Term term, TermCondition condition) => Assert.False(Algebra.ShowsZero(term, TermCondition.AllHold([condition])), why);

    // For an odd c, |u|^c is u^c where u is not below 0 only. For x = -17 the conditions hold, and this x is not tried.
    [Fact]
    public void PowersOfAnAbsoluteValue()
    {
        Assert.True(Algebra.ShowsZero(Exp(4 * Ln(x * x) / 2) - x * x * x * x, TermCondition.AllHold([new(a, ">", 0)])));
        Assert.True(Algebra.ShowsZero(Exp(3 * Ln(x * x) / 2) - x * x * x, TermCondition.AllHold([new(x, ">", 0)])));
        Assert.Equal("proved", Status(Equal("e^(4/2*ln(x^2))", "x^4", "x*(x+17)^2 >= 0")));
        Assert.Equal("unknown", Status(Equal("e^(3/2*ln(x^2))", "x^3", "x*(x+17)^2 >= 0")));
    }

    [Fact]
    public void AConditionHasAValueWhereItHolds()
    {
        foreach (var (left, right) in new[] { (1, 2), (2, 1), (2, 2), (-1, 0), (0, -1), (0, 0), (0, 1), (1, 0), (-3, -2), (-2, -3), (-2, -2), (-1, 1), (1, -1) })
            foreach (var (relation, holds) in new[] { (">", left > right), ("<", left < right), (">=", left >= right), ("<=", left <= right), ("!=", left != right) })
            {
                // Once with numbers, and once with letters, of which nothing is known before.
                Assert.Equal(holds, Enclosure.Of(TermCondition.AllHold([new(left, relation, right)]), 64) is not null);
                Assert.Equal(holds, Enclosure.Of(TermCondition.AllHold([new(x, relation, right)]), 64, left) is not null);
                Assert.Equal(holds, Enclosure.Of(TermCondition.AllHold([new(left, relation, x)]), 64, right) is not null);
                Assert.Equal(holds, Enclosure.Of(TermCondition.AllHold([new(1, ">", 0), new(x, relation, right), new(x, "!=", 100)]), 64, left) is not null);
            }
        Assert.Null(Enclosure.Of(TermCondition.AllHold([new(a, "=", Ln(-1))]), 64));
        Assert.Throws<ArgumentException>(() => TermCondition.AllHold([new(x, "=", 1)]));
        Assert.Throws<ArgumentException>(() => TermCondition.AllHold([new(a + 1, "=", 1)]));
        Assert.Throws<ArgumentException>(() => TermCondition.AllHold([new(x, "==", 1)]));
    }

    // The kernel is told that a is 1, but the claim still has an a. That is not taken for a claim about every a, also not for a = 1.
    [Fact]
    public void ALetterThatIsLeftHasNoValue()
    {
        Assert.IsType<Finding.Unknown>(ForEveryX.AreEqual(a, a, "a", new TermCondition(a, "=", 1)));
        Assert.IsType<Finding.Unknown>(ForEveryX.AreEqual(a, 1, "a", new TermCondition(a, "=", 1)));
        Assert.IsType<Finding.Unknown>(ForEveryX.AreEqual(a, 2, "a", new TermCondition(a, "=", 1)));
    }

    // c = 1 and c = a leave only a = 1, but in the claim c is one of the two. "a = 1" was refuted with a = 2.
    [Fact]
    public void ALetterHasOneValue()
    {
        TermCondition[] conditions = [new(c, "=", 1), new(a, ">", 0), new(c, "=", a)];
        Assert.Throws<ArgumentException>(() => ForEveryX.AreEqual(a, 1, "ac", conditions));
        Assert.Throws<ArgumentException>(() => ForEveryX.IsAntiderivative(a * x, 1, null, "ac", conditions));
        Assert.Throws<ArgumentException>(() => ForEveryX.ExampleWithoutF(a * x, 1, "ac", conditions));
        Assert.Throws<ArgumentException>(() => IntegralWithLetters.Is(a, 0, 1, 1, a * x, "ac", conditions));
        Assert.IsType<Finding.Refuted>(ForEveryX.AreEqual(a, 1, "ac", conditions[..2]));
        Assert.Equal("declined", JsonNode.Parse(Claims.Check("""{"left": "a", "relation": "=", "right": "1", "for_all": ["a", "c"], "if": ["c = 1", "c = a"]}"""))!["status"]!.GetValue<string>());
    }

    // ---- antiderivatives

    [Theory]
    [InlineData("arcsin(x/a)", "1/sqrt(a^2 - x^2)", "a > 0", "refuted")]
    [InlineData("-arcsin(x/a)", "1/sqrt(a^2 - x^2)", "a < 0", "refuted")]
    [InlineData("2*sqrt(a*x)/a", "x^(-1/2)/sqrt(a)", "a > 0", "proved")]
    [InlineData("arctan(x*sqrt(a/b))/sqrt(a*b)", "1/(a*x^2 + b)", "b > 0", "refuted")]
    [InlineData("x^2/2", "abs(x)", "x > 0", "refuted")]
    [InlineData("x*abs(a)", "a", "a >= 0", "refuted")]
    public void Antiderivatives(string F, string f, string condition, string without)
    {
        Assert.Equal("proved", Status(Antiderivative(F, f, condition)));
        Assert.Equal("refuted", Status(Antiderivative(F + " + 10^(-60)*x", f, condition)));
        Assert.Equal(without, Status(Antiderivative(F, f, "b > -10^9")));
    }

    // ---- a letter with a value

    [Theory]
    [InlineData("a*x", "a*cos(c*x)", "c = 0", "proved")]
    [InlineData("a*x", "a*cos(c*x)", "0 = c", "proved")]
    [InlineData("sin(c*x)/c", "cos(c*x)", "c = 1/2", "proved")]
    [InlineData("ln(x)", "x^a", "a = -1", "proved")]
    [InlineData("x*ln(b)", "ln(a)", "a = b", "proved")]
    [InlineData("c*x^2", "2*c*x", "c = a*b", "proved")]
    [InlineData("x^2*c", "2*x", "c = 1; a > 0", "proved")]
    [InlineData("a*x", "a*cos(c*x)", "c = 1", "refuted")]
    [InlineData("a*x", "a*cos(c*x)", "c = 10^(-9)", "refuted")]
    [InlineData("a*x", "a*cos(c*x)", "a > 0", "refuted")]
    public void WithAValue(string F, string f, string condition, string status) => Assert.Equal(status, Status(Antiderivative(F, f, condition)));

    [Fact]
    public void TheClaimIsWrittenWithTheValue()
    {
        Assert.Equal("for every real x, a, b, c with c = a + 1 and b > 0 for which both sides have a value: (a + 1)*x = x*(a + 1)", Claim(Equal("c*x", "x*c", "a + 1 = c; b > 0")));
        // Here x^a is 1/x, and not e^(-ln x), which has no value below 0.
        Assert.Equal("for every real x, a, b, c with a = -1 for which F = ln(x), its derivative F' with respect to x by the rules and f = 1/x have a value: F' = f. For x = -2, b = 2, c = 3, f has a value and F has none", Claim(Antiderivative("ln(x)", "x^a", "a = -1")));
    }

    // Without a value for ln(b) there is no a. So nothing is said about b = -1, also where the claim has no a.
    [Fact]
    public void TheValueHasToExist()
    {
        Assert.Equal("proved", Status(Equal("abs(b)", "b", "a = ln(b)")));
        Assert.Equal("refuted", Status(Equal("abs(b)", "b", "a = b")));
        Assert.Equal("unknown", Status(Equal("x", "x + 1", "a = ln(-1)")));
    }

    // Conditions are about the value too.
    [Fact]
    public void ConditionsUseTheValue()
    {
        Assert.Equal("proved", Status(Equal("abs(b + 1)", "b + 1", "a > 0; a = b + 1")));
        Assert.Equal("unknown", Status(Equal("x", "x + 1", "a > 0; a = -1")));
        Assert.Equal("refuted", Status(Equal("x", "x + 1", "a > 0; a = 1")));
    }

    // ---- the answer

    [Theory]
    [InlineData("x > 0; x < 0")]
    [InlineData("0*x > 0")]
    [InlineData("0 > 0")]
    [InlineData("0*x != 0")]
    [InlineData("x < x")]
    [InlineData("a^2 < 0")]
    [InlineData("1 > 2")]
    [InlineData("a = 1; a != 1")]
    public void ConditionsThatNeverHold(string conditions)
    {
        foreach (var right in new[] { "x", "x + 1" })
        {
            var answer = Equal("x", right, conditions);
            Assert.Equal("unknown", Status(answer));
            Assert.EndsWith(" found for which the conditions hold, so the claim may be about nothing", Reason(answer));
        }
    }

    [Fact]
    public void ConditionsHoldButNoSideHasAValue() => Assert.EndsWith(" found for which the conditions hold and all of it has a value", Reason(Equal("ln(x)", "ln(x)", "x < 0")));

    [Fact]
    public void ConditionsInTheClaim()
    {
        Assert.Equal("for every real x, a, b, c with x > 0 and a != 1 and b*b <= 4 for which both sides have a value: sqrt(x*x) = x", Claim(Equal("abs(x)", "x", "x>0;a!=1;b^2<=4;x > 0")));
        Assert.EndsWith(": sqrt(x*x) = x. A condition holds only where both of its sides have a value", Claim(Equal("abs(x)", "x", "ln(x) != 0")));
        foreach (var condition in new[] { "1/x > 0", "sqrt(x) > 0", "b/(2*x) > 0", "abs(1/a + 1) > 0", "abs(abs(b) + ln(c)) > 0", "x > sqrt(a*b)", "0 < abs(x)/abs(a)", "e^(1/b) > 0", "sin(1/b) + 2 > 0", "arctan(cos(sqrt(b))) > 0", "ln(a)/2 > 0", "a*(2 + 1/b)*x > 0", "a = 1/b" }) Assert.EndsWith(" where both of its sides have a value", Claim(Equal("abs(x)", "x", condition)));
        foreach (var condition in new[] { "x > 1/2", "x > pi/2", "x/3 >= 0", "abs(x) != 1", "abs(x - a) < 1", "x = 1/2", "x > sqrt(2)", "x > ln(3)/7", "x > 1/ln(3)", "abs(abs(x - 3) + 2*a) >= 0", "e^x > 0", "sin(cos(arctan(x))) < 7", "a = b/3 + pi" }) Assert.DoesNotContain("A condition holds", (string?)Equal("abs(x)", "x", condition)["claim"] ?? "");
        // The other note is about conditions too.
        Assert.Contains("base^exponent is exp(exponent*ln(base))", Claim(Equal("x", "x", "x^(1/3) > 0")));
        // F has no value for x = -2, but the claim is about x > 0 only.
        Assert.Contains("For x = -2, a = 2, b = 3, c = 5, f has a value and F has none", Claim(Antiderivative("ln(x)", "1/x", "a > 0")));
        foreach (var condition in new[] { "x > 0", "x^3 > 0", "a*x > 0; a > 0" }) Assert.DoesNotContain("has none", Claim(Antiderivative("ln(x)", "1/x", condition)));
    }

    // Each has x between two numbers where none of the usual examples is.
    [Theory]
    [InlineData("3/7 < x; x < 4/9")]
    [InlineData("x > 10^7")]
    [InlineData("x < -10^7")]
    [InlineData("x < 4/9; x > 0; x > 3/7; x < 1")]
    [InlineData("x > 10^7; x > 1")]
    [InlineData("x < -10^7; x < 1")]
    [InlineData("x > 1; x > 10^7")]
    [InlineData("x < 1; x < -10^7")]
    [InlineData("x >= 1/7; x <= 1/7")]
    [InlineData("pi < x; x < 22/7")]
    public void ThereAreExamples(string conditions)
    {
        Assert.Equal("proved", Status(Equal("(x + 1)^2", "x^2 + 2*x + 1", conditions)));
        Assert.Equal("refuted", Status(Equal("x", "x + 10^(-9)", conditions)));
    }

    [Theory]
    [InlineData("a", "'a' is not a condition: write one such as a > 0, a >= 0, a != 0 or a = 0, and 0 < a < 1 as two")]
    [InlineData("0 < a < 1", "'0 < a < 1' is not a condition: write one such as a > 0, a >= 0, a != 0 or a = 0, and 0 < a < 1 as two")]
    [InlineData("a == 1", "'a == 1' is not a condition: write one such as a > 0, a >= 0, a != 0 or a = 0, and 0 < a < 1 as two")]
    [InlineData("", "'' is not a condition: write one such as a > 0, a >= 0, a != 0 or a = 0, and 0 < a < 1 as two")]
    [InlineData("x = 1", "'x = 1' is not read: a condition with = gives a value to one of the letters in \"for_all\" other than x, such as c = 0 or c = a^2")]
    [InlineData("a + b = 1", "'a + b = 1' is not read: a condition with = gives a value to one of the letters in \"for_all\" other than x, such as c = 0 or c = a^2")]
    [InlineData("ab = 1", "'ab = 1' is not read: a condition with = gives a value to one of the letters in \"for_all\" other than x, such as c = 0 or c = a^2")]
    [InlineData("= 1", "'= 1' is not read: a condition with = gives a value to one of the letters in \"for_all\" other than x, such as c = 0 or c = a^2")]
    [InlineData("d = 1", "'d = 1' is not read: a condition with = gives a value to one of the letters in \"for_all\" other than x, such as c = 0 or c = a^2")]
    [InlineData("a = 1; 2 = a", "'a' is given a value twice")]
    [InlineData("a = a", "'a' cannot be in the value that a condition gives a letter, as it is given a value itself")]
    [InlineData("a = b; b = a", "'b' cannot be in the value that a condition gives a letter, as it is given a value itself")]
    [InlineData("c = x", "'x' cannot be in the value that a condition gives a letter, as the derivative is by x")]
    [InlineData("a > 0; a >", "'' ends too early")]
    [InlineData("a = 0; 1/a > 0", "a division by 0")]
    public void Declined(string conditions, string reason)
    {
        var answer = Antiderivative("x", "1", conditions);
        Assert.Equal("declined", Status(answer));
        Assert.Equal(reason, Reason(answer));
    }

    // Without a derivative, a letter can be equal to something with x.
    [Fact]
    public void XInAValue() => Assert.Equal("proved", Status(Equal("c^2", "x^2 + 2*x + 1", "c = x + 1")));

    [Fact]
    public void OnlyForClaimsAboutEveryX()
    {
        static JsonNode Check(string request) => JsonNode.Parse(Claims.Check(request))!;
        Assert.Equal("declined", Status(Check("""{"left": "2", "relation": "=", "right": "2", "if": ["1 > 0"]}""")));
        Assert.Equal("declined", Status(Check("""{"integral_of": "x", "from": "0", "to": "1", "is": "1/2", "if": ["1 > 0"]}""")));
        Assert.Equal("declined", Status(Check("""{"left": "x", "relation": "=", "right": "x", "for_all": "x", "if": "x > 0"}""")));
        Assert.Equal("declined", Status(Check("""{"left": "x", "relation": "=", "right": "x", "for_all": "x", "if": [1]}""")));
        Assert.Equal("there may be up to 10 conditions", Reason(Equal("x", "x", string.Join(';', Enumerable.Repeat("x > 0", 11)))));
        Assert.Equal("proved", Status(Equal("x", "x", string.Join(';', Enumerable.Repeat("x > 0", 10)))));
        // No condition is as before.
        Assert.Equal(Claims.Check("""{"left": "x", "relation": "=", "right": "abs(x)", "for_all": "x"}"""), Claims.Check("""{"left": "x", "relation": "=", "right": "abs(x)", "for_all": "x", "if": []}"""));
        // The functions in the conditions count too.
        var many = string.Join("+", Enumerable.Range(1, 51).Select(k => $"sin({k}*x)"));
        Assert.StartsWith("checking this would take too long", Reason(Equal("x", "x", many + " > 0")));
    }

    // An inequality says nothing about conditions yet. So one that has both gets no verdict, as that would be about other numbers.
    [Theory]
    [InlineData("\"left\": \"x + 1/x\", \"relation\": \">=\", \"right\": \"2\", \"for_all\": \"x\"", "refuted", "x > 0")]
    [InlineData("\"left\": \"1/x\", \"relation\": \">\", \"right\": \"0\", \"for_all\": [\"x\"]", "refuted", "x > 0")]
    [InlineData("\"left\": \"x\", \"relation\": \"!=\", \"right\": \"1\", \"for_all\": \"x\"", "refuted", "x != 1")]
    [InlineData("\"left\": \"x^2\", \"relation\": \"<=\", \"right\": \"x\", \"for_all\": \"x\"", "refuted", "x >= 0; x <= 1")]
    [InlineData("\"left\": \"1/x\", \"relation\": \"<\", \"right\": \"1/x + 1\", \"for_all\": \"x\"", "proved", "1/x > 0")]
    [InlineData("\"left\": \"x^2\", \"relation\": \">\", \"right\": \"-1\", \"for_all\": \"x\"", "proved", "x > 1; x < 0")]
    [InlineData("\"left\": \"x^2\", \"relation\": \">\", \"right\": \"1\", \"solution\": [\"(-infinity, -1)\", \"(1, infinity)\"]", "proved", "x > 0")]
    [InlineData("\"left\": \"x^2\", \"relation\": \"=\", \"right\": \"1\", \"solution\": [\"1\"]", "refuted", "x > 0")]
    public void NotForInequalities(string claim, string without, string conditions)
    {
        Assert.Equal(without, Status(JsonNode.Parse(Claims.Check($"{{{claim}}}"))!));
        foreach (var list in new[] { "[]", $"[{string.Join(", ", conditions.Split("; ").Select(one => $"\"{one}\""))}]", $"\"{conditions}\"" })
        {
            var answer = JsonNode.Parse(Claims.Check($"{{{claim}, \"if\": {list}}}"))!;
            Assert.Equal("declined", Status(answer));
            Assert.Equal("an inequality, or a claim with \"solution\", cannot have conditions for now: \"if\" is for claims with = and for antiderivatives, for all x", Reason(answer));
            Assert.Null(answer["claim"]);
        }
    }

    [Theory]
    [InlineData(">")]
    [InlineData("<")]
    [InlineData(">=")]
    [InlineData("<=")]
    [InlineData("!=")]
    public void NotForInequalitiesWithLetters(string relation)
    {
        var answer = JsonNode.Parse(Claims.Check($$"""{"left": "x^2", "relation": "{{relation}}", "right": "c", "for_all": ["x", "c"], "if": ["c = -1"]}"""))!;
        Assert.Equal("declined", Status(answer));
        Assert.Equal("with other letters than x, \"relation\" has to be = for now", Reason(answer));
    }
}
