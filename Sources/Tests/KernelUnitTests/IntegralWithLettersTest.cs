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

/// <summary>Claims about integrals from a to b, for all numbers for the letters in them.</summary>
public class IntegralWithLettersTest
{
    private static readonly Term x = X, a = Letter('a'), b = Letter('b');

    // The conditions are separated by ;
    private static JsonNode Ask(string f, string from, string to, string value, string F, string conditions = "")
        => JsonNode.Parse(Claims.Check(new JsonObject
        {
            ["integral_of"] = f, ["from"] = from, ["to"] = to, ["is"] = value, ["antiderivative"] = F, ["for_all"] = new JsonArray("a", "b", "c", "n", "t"),
            ["if"] = new JsonArray([.. conditions.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(one => (JsonNode)one)])
        }.ToJsonString()))!;

    private static string Status(JsonNode answer) => (string)answer["status"]!;
    private static string Reason(JsonNode answer) => (string)answer["reason"]!;

    [Theory]
    [InlineData("a*x", "0", "1", "a/2", "a*x^2/2")]
    [InlineData("x^2", "0", "b", "b^3/3", "x^3/3")]
    [InlineData("c", "a", "b", "c*(b - a)", "c*x")]
    [InlineData("x^3", "a", "b", "(b^4 - a^4)/4", "x^4/4")]
    [InlineData("(x - a)*(b - x)", "a", "b", "(b - a)^3/6", "-x^3/3 + (a + b)*x^2/2 - a*b*x")]
    [InlineData("e^x", "0", "t", "e^t - 1", "e^x")]
    [InlineData("e^(a*x)", "0", "1", "(e^a - 1)/a", "e^(a*x)/a", "a != 0")]
    [InlineData("x*e^(a*x)", "0", "1", "e^a/a - (e^a - 1)/a^2", "(x/a - 1/a^2)*e^(a*x)", "a != 0")]
    [InlineData("sin(x)", "a", "b", "cos(a) - cos(b)", "-cos(x)")]
    [InlineData("sin(a*x)", "0", "pi/a", "2/a", "-cos(a*x)/a", "a > 0")]
    [InlineData("1/(1 + x^2)", "0", "t", "arctan(t)", "arctan(x)")]
    [InlineData("1/(e^x + 1)", "0", "t", "t - ln(1 + e^t) + ln(2)", "x - ln(1 + e^x)")]
    // No order of a and b is needed.
    [InlineData("1/x", "a", "b", "ln(b/a)", "ln(x)", "a > 0;b > a")]
    [InlineData("1/x", "a", "b", "ln(b/a)", "ln(x)", "a > 0;b > 0")]
    [InlineData("1/x", "a", "b", "ln(b/a)", "ln(-x)", "a < 0;b < 0")]
    [InlineData("1/x^2", "a", "b", "1/a - 1/b", "-1/x", "a > 0;b > 0")]
    [InlineData("1/(x + a)", "0", "1", "ln((1 + a)/a)", "ln(x + a)", "a > 0")]
    [InlineData("1/(x + a)", "0", "1", "ln((1 + a)/a)", "ln(abs(x + a))", "a < -1")]
    [InlineData("1/(a*x + b)", "0", "1", "ln((a + b)/b)/a", "ln(a*x + b)/a", "a > 0;b > 0")]
    [InlineData("1/(x - c)", "a", "b", "ln((b - c)/(a - c))", "ln(abs(x - c))", "a > c;b > c")]
    [InlineData("x/(x + a)", "0", "b", "b - a*ln((a + b)/a)", "x - a*ln(x + a)", "a > 0;b >= 0")]
    [InlineData("1/((x + a)*(x + b))", "0", "1", "ln((1 + a)*b/((1 + b)*a))/(b - a)", "ln((x + a)/(x + b))/(b - a)", "a > 0;b > a")]
    [InlineData("1/(a^2 - x^2)", "0", "b", "ln((a + b)/(a - b))/(2*a)", "ln((a + x)/(a - x))/(2*a)", "b > 0;a > b")]
    // x^2 + a^2 is above 0 for all x, and the ends say nothing.
    [InlineData("1/(x^2 + a^2)", "0", "a", "pi/(4*a)", "arctan(x/a)/a", "a != 0")]
    [InlineData("1/(x^2 + a^2)", "-1", "2", "(arctan(2/a) - arctan(-1/a))/a", "arctan(x/a)/a", "a != 0")]
    [InlineData("1/(x^2 + 2*a*x + 2*a^2)", "0", "1", "(arctan((1 + a)/a) - pi/4)/a", "arctan((x + a)/a)/a", "a > 0")]
    // The ends are fractions with letters.
    [InlineData("1/(x + 1)", "a/b", "b/a", "ln(b/a)", "ln(x + 1)", "a > 0;b > 0")]
    [InlineData("1/(x + 1)", "a/b", "b/a", "ln(b/a)", "ln(x + 1)", "a < 0;b < 0")]
    [InlineData("1/(x + 1)", "0", "1/b", "ln(1 + 1/b)", "ln(x + 1)", "b < -1")]
    [InlineData("x*sqrt(4 - x^2)", "0", "1/b", "(8 - (4 - 1/b^2)*sqrt(4 - 1/b^2))/3", "-(4 - x^2)*sqrt(4 - x^2)/3", "b < -1")]
    [InlineData("1/(x^3 + 1)^2*x^2", "0", "1/a", "(1 - a^3/(1 + a^3))/3", "-1/(3*(x^3 + 1))", "a > 0")]
    // Roots. F' has no value for x = 0, or for the x for which x = c, and that is one x for each c.
    [InlineData("sqrt(x)", "0", "b", "2/3*b*sqrt(b)", "2/3*x*sqrt(x)", "b >= 0")]
    [InlineData("1/sqrt(x)", "a", "b", "2*sqrt(b) - 2*sqrt(a)", "2*sqrt(x)", "a > 0;b > 0")]
    [InlineData("sqrt(a^2 - x^2)", "0", "a", "pi*a^2/4", "x*sqrt(a^2 - x^2)/2 + a^2/2*arcsin(x/a)", "a > 0")]
    [InlineData("sqrt(a^2 - x^2)", "-a", "a", "pi*a^2/2", "x*sqrt(a^2 - x^2)/2 + a^2/2*arcsin(x/a)", "a > 0")]
    [InlineData("x*sqrt(a^2 - x^2)", "0", "a", "a^3/3", "-(a^2 - x^2)*sqrt(a^2 - x^2)/3", "a > 0")]
    [InlineData("x/sqrt(x^2 + a^2)", "0", "b", "sqrt(a^2 + b^2) - a", "sqrt(x^2 + a^2)", "a > 0")]
    [InlineData("abs(x)", "a", "b", "(b*abs(b) - a*abs(a))/2", "x*abs(x)/2")]
    [InlineData("abs(x - c)", "0", "1", "((1 - c)*abs(1 - c) + c*abs(c))/2", "(x - c)*abs(x - c)/2")]
    // Whatever a and b are, the coefficient of x is -1. So the root is 0 for few x only.
    [InlineData("a", "0", "1", "a", "a*x + 0*sqrt((a*x^2 - x + b)^2)")]
    // Logarithms, and powers that are written with them.
    [InlineData("ln(x)", "1", "a", "a*ln(a) - a + 1", "x*ln(x) - x", "a > 0")]
    [InlineData("1/(x*ln(x))", "a", "b", "ln(ln(b)/ln(a))", "ln(ln(x))", "a > 1;b > a")]
    [InlineData("a^x", "0", "1", "(a - 1)/ln(a)", "a^x/ln(a)", "a > 0;a != 1")]
    [InlineData("x^n", "1", "b", "(b^(n + 1) - 1)/(n + 1)", "x^(n + 1)/(n + 1)", "n > 0;b > 0")]
    [InlineData("1/(x + pi)", "0", "a", "ln((a + pi)/pi)", "ln(x + pi)", "a > 0")]
    // Sines are from -1 to 1.
    [InlineData("1/(a + cos(x))", "0", "pi", "pi/sqrt(a^2 - 1)", "(x - 2*arctan(sin(x)/(a + sqrt(a^2 - 1) + cos(x))))/sqrt(a^2 - 1)", "a > 1")]
    [InlineData("sin(x)/(2 - cos(x))", "a", "b", "ln((2 - cos(b))/(2 - cos(a)))", "ln(2 - cos(x))")]
    [InlineData("cos(x)/(2 + sin(x))", "a", "b", "ln((2 + sin(b))/(2 + sin(a)))", "ln(2 + sin(x))")]
    // c is 2, and 1/a.
    [InlineData("c*x", "0", "1", "1", "x^2", "c = 2")]
    [InlineData("1/(x + c)", "0", "1", "ln(1 + a)", "ln(x + c)", "c = 1/a;a > 0")]
    // 1/a > -1 with a below 0 says that a is below -1.
    [InlineData("1/(x + a)", "0", "1", "ln((1 + a)/a)", "ln(-x - a)", "a < 0;1/a > -1")]
    // That the first condition has a value follows from the second and the third.
    [InlineData("1/(x - 1)", "a", "b", "ln((b - 1)/(a - 1))", "ln(x - 1)", "ln(b/a) > 0;a > 1;b > 1")]
    public void Proved(string f, string from, string to, string value, string F, string conditions = "")
    {
        Assert.Null((string?)Ask(f, from, to, value, F, conditions)["reason"]);
        Assert.Equal("proved", Status(Ask(f, from, to, value, F, conditions)));
        Assert.Equal("proved", Status(Ask(f, to, from, $"-({value})", F, conditions)));
        // Another number is refuted, and the reason says which one is larger.
        Assert.Matches(@"^(for .* )?F\(b\) - F\(a\) is larger$", Reason(Ask(f, from, to, $"{value} - 10^(-40)", F, conditions)));
        Assert.Matches("^(for .* )?the claimed value is larger$", Reason(Ask(f, from, to, $"{value} + 10^(-40)", F, conditions)));
    }

    // The condition that is missing, or weaker, is what the proof needs. Each of these claims is false or has no value for some numbers.
    [Theory]
    [InlineData("e^(a*x)", "0", "1", "(e^a - 1)/a", "e^(a*x)/a", "", "a is not 0")]
    [InlineData("1/x", "a", "b", "ln(b/a)", "ln(abs(x))", "b > a;a != 0;b != 0", "b/a is above 0")]
    [InlineData("1/x", "a", "b", "ln(abs(b)) - ln(abs(a))", "ln(abs(x))", "b > a;a != 0;b != 0", "sqrt(x*x) is above 0")]
    [InlineData("1/x", "a", "b", "ln(b/a)", "ln(abs(x))", "a*b > 0", "a is not 0")]
    [InlineData("1/x", "-a", "a", "0", "ln(abs(x))", "a > 0", "sqrt(x*x) is above 0")]
    [InlineData("1/(x + a)", "0", "1", "ln(abs((1 + a)/a))", "ln(abs(x + a))", "a != 0;a != -1", "sqrt((x + a)*(x + a)) is above 0")]
    [InlineData("1/(x + a)", "0", "1", "ln((1 + a)/a)", "ln(x + a)", "a >= 0", "a is not 0")]
    [InlineData("1/x^2", "-1", "a", "-1/a - 1", "-1/x", "a > 0", "x is not 0")]
    [InlineData("1/(x - a)^2", "0", "1", "1/(a - 1) - 1/a", "1/(a - x)", "a != 0;a != 1", "a - x is not 0")]
    [InlineData("1/(x^2 + a^2)", "-1", "1", "(arctan(1/a) - arctan(-1/a))/a", "arctan(x/a)/a", "", "a is not 0")]
    [InlineData("1/(x^2 - a^2)", "0", "1", "ln(abs((1 - a)/(1 + a)))/(2*a)", "ln(abs((x - a)/(x + a)))/(2*a)", "a > 0;a != 1", "sqrt((x - a)/(x + a)*((x - a)/(x + a))) is above 0")]
    [InlineData("sqrt(x)", "a", "b", "2/3*(b*sqrt(b) - a*sqrt(a))", "2/3*x*sqrt(x)", "b > a", "b is at least 0")]
    [InlineData("1/(a + cos(x))", "0", "pi", "pi/sqrt(a^2 - 1)", "(x - 2*arctan(sin(x)/(a + sqrt(a^2 - 1) + cos(x))))/sqrt(a^2 - 1)", "a >= 1", "sqrt(a*a - 1) is not 0")]
    [InlineData("cos(x)/(1 + sin(x))", "a", "b", "ln((1 + sin(b))/(1 + sin(a)))", "ln(1 + sin(x))", "", "1 + sin(a) is not 0")]
    // A sine is not only from -1/2 to 1/2, an arctangent not only from -1 to 1, and a logarithm not only above 0.
    [InlineData("cos(x)/(3/4 + sin(x))", "0", "b", "ln(1 + 4/3*sin(b))", "ln(3/4 + sin(x))", "", "1 + 4/3*sin(b) is above 0")]
    [InlineData("sin(x)/(3/4 + cos(x))", "0", "b", "ln(7/4) - ln(3/4 + cos(b))", "-ln(3/4 + cos(x))", "", "3/4 + cos(b) is above 0")]
    [InlineData("sin(x)/(1/2 - cos(x))", "pi", "b", "ln(1/2 - cos(b)) - ln(3/2)", "ln(1/2 - cos(x))", "", "1/2 - cos(b) is above 0")]
    [InlineData("1/((1 + x^2)*(5/4 + arctan(x)))", "0", "b", "ln(5/4 + arctan(b)) - ln(5/4)", "ln(5/4 + arctan(x))", "", "5/4 + arctan(b) is above 0")]
    [InlineData("1/((1 + x^2)*(5/4 - arctan(x)))", "0", "b", "ln(5/4) - ln(5/4 - arctan(b))", "-ln(5/4 - arctan(x))", "", "5/4 - arctan(b) is above 0")]
    [InlineData("1/(x*ln(x))", "a", "b", "ln(ln(b)) - ln(ln(a))", "ln(ln(x))", "a > 0;b > 0", "ln(b) is above 0")]
    [InlineData("1/(x*ln(x)^2)", "a", "b", "1/ln(a) - 1/ln(b)", "-1/ln(x)", "a > 0;b > 0", "ln(a) is not 0")]
    // The conditions hold only where both sides have a value.
    [InlineData("a*x", "0", "1", "a/2", "a*x^2/2", "ln(a) != 0", "a is above 0")]
    [InlineData("c*x", "0", "1", "1/(2*a)", "c*x^2/2", "c = 1/a", "a is not 0")]
    // For a = 1, the derivative of F by the rules has a value for no x. Then F' = f says nothing.
    [InlineData("a", "0", "1", "a", "a*x + 0*sqrt((a - 1)^2)", "", "2*sqrt((a - 1)*(a - 1)) is not 0")]
    [InlineData("a", "0", "1", "a", "a*x + 0*sqrt(x^2*(a - 1)^2)", "", "2*sqrt(x*x*((a - 1)*(a - 1))) is not 0")]
    [InlineData("a", "0", "1", "a", "a*x + 0*sqrt((a - 1)^2*x^2)", "", "2*sqrt((a - 1)*(a - 1)*(x*x)) is not 0")]
    [InlineData("a", "0", "1", "a", "a*x + 0*sqrt((a*x - x)^2)", "", "2*sqrt((a*x - x)*(a*x - x)) is not 0")]
    [InlineData("a", "0", "1", "a", "a*x + 0*sqrt((a*x^2 - x^2 + b*x + c)^2)", "", "2*sqrt((a*(x*x) - x*x + b*x + c)*(a*(x*x) - x*x + b*x + c)) is not 0")]
    // The same for x above 0, where |x| - x is 0, and so is |1/x| - 1/x.
    [InlineData("a", "1", "2", "a", "a*x + 0*sqrt((abs(x) - x)^2)", "", "2*sqrt((sqrt(x*x) - x)*(sqrt(x*x) - x)) is not 0")]
    [InlineData("a", "1", "2", "a", "a*x + 0*sqrt((abs(1/x) - 1/x)^2)", "", "2*sqrt((sqrt(1/x*(1/x)) - 1/x)*(sqrt(1/x*(1/x)) - 1/x)) is not 0")]
    // 1/a > -2 holds for a = -1 too, and there is a pole at x = 1 then. In the next one, it is at -1/a.
    [InlineData("1/(x + 2*a + 1)", "0", "1", "ln((2*a + 2)/(2*a + 1))", "ln(x + 2*a + 1)", "a != 0;1/a > -2", "(2*a + 2)/(2*a + 1) is above 0")]
    [InlineData("1/(1/a + x)", "0", "1", "ln(abs(1/a + 1)) - ln(abs(1/a))", "ln(abs(1/a + x))", "a != 0;a != -1", "sqrt((1/a + x)*(1/a + x)) is above 0")]
    // For these a and b, x + a is below 0.
    [InlineData("1/(x + a)", "0", "1/b", "0", "ln(x + a)", "a < 0;b < 0", "x + a is above 0")]
    // 2 is between the ends if a is below 1/2.
    [InlineData("1/(2 - x)", "0", "1/a", "ln(2) - ln(abs(2 - 1/a))", "-ln(abs(2 - x))", "a > 0;a != 1/2", "sqrt((2 - x)*(2 - x)) is above 0")]
    // The value has none for a = 0, and so has f for x = 0, though both are right elsewhere.
    [InlineData("a*x", "0", "1", "a^2/(2*a)", "a*x^2/2", "", "2*a is not 0")]
    [InlineData("a*x^2/x", "0", "1", "a/2", "a*x^2/2", "", "x is not 0")]
    [InlineData("a*x", "0", "1", "a/2 + 0*ln(a)", "a*x^2/2", "a >= 0", "a is above 0")]
    // An improper integral is not proved here.
    [InlineData("1/sqrt(x)", "0", "b", "2*sqrt(b)", "2*sqrt(x)", "b > 0", "sqrt(x) is not 0")]
    [InlineData("ln(x)", "0", "b", "b*ln(b) - b", "x*ln(x) - x", "b > 0", "x is above 0")]
    public void NotShownToHaveAValue(string f, string from, string to, string value, string F, string conditions, string what)
        => Assert.Equal(("unknown", $"it is not shown that {what}, for all letters and every x from a to b"), (Status(Ask(f, from, to, value, F, conditions)), Reason(Ask(f, from, to, value, F, conditions))));

    /// <summary>F has a jump at x = c, and its derivative is f everywhere else. So F(b) - F(a) is not the integral if c is between a and b.</summary>
    [Theory]
    [InlineData("arctan(1/(x - c))", "-1/(1 + (x - c)^2)")]
    [InlineData("arctan(x - c) + arctan(1/(x - c))", "0")]
    [InlineData("(x - c)/abs(x - c)", "0")]
    [InlineData("abs(x - c)/(x - c)", "0")]
    [InlineData("sqrt((x - c)^2)/(x - c) + a*x", "a")]
    [InlineData("arctan((x + c)/(1 - c*x)) - arctan(x)", "0")]
    [InlineData("1/(1 + e^(1/(x - c)))", "e^(1/(x - c))/((x - c)^2*(1 + e^(1/(x - c)))^2)")]
    public void AJumpBetweenTheEnds(string F, string f)
    {
        string At(string end) => $"({F.Replace("x", $"({end})")})";
        foreach (var (from, to, conditions) in new[] { ("0", "1", ""), ("0", "1", "c > 0"), ("0", "1", "c > 1/2"), ("0", "b", "b > 0;c > 0"), ("a", "b", "a != c;b != c"), ("a", "b", "a < c;b > c"), ("-1", "1", "c != 0;c^2 < 1") })
            Assert.Equal("unknown", Status(Ask(f, from, to, $"{At(to)} - {At(from)}", F, conditions)));
    }

    // Beyond the ends such a point does no harm.
    [Theory]
    [InlineData("0", "1", "c > 1")]
    [InlineData("0", "1", "c < 0")]
    [InlineData("a", "b", "a > c;b > c")]
    public void AJumpBeyondTheEnds(string from, string to, string conditions)
        => Assert.Equal("proved", Status(Ask("-1/(1 + (x - c)^2)", from, to, $"arctan(1/({to} - c)) - arctan(1/({from} - c))", "arctan(1/(x - c))", conditions)));

    [Theory]
    [InlineData("a*x", "0", "1", "a/2", "a*x^2", "", "F' = f is false for the antiderivative F that was given: for x = 2, a = 2, b = 3, c = 5, n = 7, t = 11 F' is larger")]
    [InlineData("a + arctan(x + 1) - arctan(x) - arctan(1/(1 + x + x^2))", "0", "1", "a", "a*x", "", "F' = f is not proved for the antiderivative F that was given: no numbers for the letters were found for which they differ, and it is not proved that there is none")]
    // Conditions that never hold.
    [InlineData("a*x", "0", "1", "a/2", "a*x^2/2", "a > 1;a < 0", "F' = f is not proved for the antiderivative F that was given: no numbers for the letters were found for which the conditions hold, so the claim may be about nothing")]
    [InlineData("a*x", "0", "1", "a", "a*x^2/2", "a^2 < 0", "F' = f is not proved for the antiderivative F that was given: no numbers for the letters were found for which the conditions hold, so the claim may be about nothing")]
    [InlineData("e^(-a*x)", "0", "infinity", "1/a", "-e^(-a*x)/a", "a > 0", "with letters, both ends have to be numbers for now")]
    [InlineData("e^(a*x)", "-oo", "0", "1/a", "e^(a*x)/a", "a > 0", "with letters, both ends have to be numbers for now")]
    // The two are equal, and the algebra does not show it.
    [InlineData("1/(1 + e^(a*x))", "-1", "1", "1", "x - ln(1 + e^(a*x))/a", "a != 0", "no numbers for the letters were found for which they differ, and it is not proved that there is none")]
    public void Unknown(string f, string from, string to, string value, string F, string conditions, string reason)
        => Assert.Equal(("unknown", reason), (Status(Ask(f, from, to, value, F, conditions)), Reason(Ask(f, from, to, value, F, conditions))));

    [Theory]
    [InlineData("""{"integral_of": "1/x", "from": "a", "to": "b", "is": "ln(b/a)", "antiderivative": "ln(x)", "for_all": ["a", "b"], "if": ["a > 0", "b > 0"]}""",
        """{"status":"proved","claim":"for every real a, b with a > 0 and b > 0: the integral of 1/x by x from a to b is ln(b/a)"}""")]
    [InlineData("""{"integral_of": "1/x", "from": "a", "to": "b", "is": "ln(a/b)", "antiderivative": "ln(x)", "for_all": ["a", "b"], "if": ["a > 0", "b > 0"]}""",
        """{"status":"refuted","reason":"for a = 2, b = 5 F(b) - F(a) is larger","claim":"for every real a, b with a > 0 and b > 0: the integral of 1/x by x from a to b is ln(a/b)"}""")]
    [InlineData("""{"integral_of": "a*x", "from": "0", "to": "1", "is": "a/2", "antiderivative": "a*x^2/2", "for_all": ["a"]}""",
        """{"status":"proved","claim":"for every real a: the integral of a*x by x from 0 to 1 is a/2"}""")]
    // If each letter has a value, there are no numbers to name, and x is none of them.
    [InlineData("""{"integral_of": "a*x", "from": "0", "to": "1", "is": "1", "antiderivative": "a*x^2/2", "for_all": ["a"], "if": ["a = 1"]}""",
        """{"status":"refuted","reason":"the claimed value is larger","claim":"for every real a with a = 1: the integral of 1*x by x from 0 to 1 is 1"}""")]
    [InlineData("""{"integral_of": "a*x", "from": "0", "to": "1", "is": "1/3", "antiderivative": "a*x^2/2", "for_all": ["a"], "if": ["a = 1"]}""",
        """{"status":"refuted","reason":"F(b) - F(a) is larger","claim":"for every real a with a = 1: the integral of 1*x by x from 0 to 1 is 1/3"}""")]
    // The value is near 10^-476, and that is too small to be seen.
    [InlineData("""{"integral_of": "0", "from": "0", "to": "1", "is": "1 + e^(-e^7) - 1", "antiderivative": "a", "for_all": ["a"], "if": ["a = 1"]}""",
        """{"status":"unknown","reason":"no numbers for the letters were found for which they differ, and it is not proved that there is none","claim":"for every real a with a = 1: the integral of 0 by x from 0 to 1 is 1 + exp(-exp(7)) - 1"}""")]
    // An x in the list says nothing.
    [InlineData("""{"integral_of": "a*x", "from": "0", "to": "1", "is": "a/2", "antiderivative": "a*x^2/2", "for_all": ["x", "a"], "if": []}""",
        """{"status":"proved","claim":"for every real a: the integral of a*x by x from 0 to 1 is a/2"}""")]
    [InlineData("""{"integral_of": "c*x", "from": "0", "to": "1", "is": "ln(a)/2", "antiderivative": "c*x^2/2", "for_all": ["a", "c"], "if": ["c = ln(a)", "a > 0"]}""",
        """{"status":"proved","claim":"for every real a, c with c = ln(a) and a > 0: the integral of ln(a)*x by x from 0 to 1 is ln(a)/2. A condition holds only where both of its sides have a value"}""")]
    // The note is about f, the ends and the value, and not about F.
    [InlineData("""{"integral_of": "a^x", "from": "0", "to": "1", "is": "(a - 1)/ln(a)", "antiderivative": "a^x/ln(a)", "for_all": ["a"], "if": ["a > 1"]}""",
        """{"status":"proved","claim":"for every real a with a > 1: the integral of exp(x*ln(a)) by x from 0 to 1 is (a - 1)/ln(a). Here base^exponent is exp(exponent*ln(base)) where exponent is not a whole number that is written out, so base has to be above 0"}""")]
    [InlineData("""{"integral_of": "1", "from": "0", "to": "a^b", "is": "a^b", "antiderivative": "x", "for_all": ["a", "b"], "if": ["a > 1"]}""",
        """{"status":"proved","claim":"for every real a, b with a > 1: the integral of 1 by x from 0 to exp(b*ln(a)) is exp(b*ln(a)). Here base^exponent is exp(exponent*ln(base)) where exponent is not a whole number that is written out, so base has to be above 0"}""")]
    [InlineData("""{"integral_of": "1", "from": "0", "to": "2^a", "is": "2^a", "antiderivative": "x + a^b*0", "for_all": ["a", "b"], "if": ["a > 1"]}""",
        """{"status":"proved","claim":"for every real a, b with a > 1: the integral of 1 by x from 0 to exp(a*ln(2)) is exp(a*ln(2))"}""")]
    [InlineData("""{"integral_of": "a*x", "from": "0", "to": "1", "is": "a/2", "for_all": ["a"]}""",
        """{"status":"unknown","reason":"with letters, this can only be proved with an antiderivative","claim":"for every real a: the integral of a*x by x from 0 to 1 is a/2"}""")]
    [InlineData("""{"integral_of": "a", "from": "-inf", "to": "\u221e", "is": "0", "antiderivative": "a*x", "for_all": ["a"]}""",
        """{"status":"unknown","reason":"with letters, both ends have to be numbers for now","claim":"for every real a: the integral of a by x from -infinity to infinity is 0"}""")]
    public void Answers(string request, string answer) => Assert.Equal(answer, Claims.Check(request));

    [Theory]
    [InlineData("""{"integral_of": "x", "from": "0", "to": "1", "is": "1/2", "for_all": ["x"]}""", "\"for_all\" has no letter other than x: leave it out if there is none, as x is the variable of the integral")]
    [InlineData("""{"integral_of": "x", "from": "0", "to": "1", "is": "1/2", "for_all": "x"}""", "for an integral, \"for_all\" has to be a list of the letters in it other than x, as in [\"a\", \"b\"]")]
    [InlineData("""{"integral_of": "x", "from": "0", "to": "1", "is": "1/2", "for_all": ["a", "a"]}""", "a letter is twice in \"for_all\"")]
    [InlineData("""{"integral_of": "x", "from": "0", "to": "1", "is": "1/2", "for_all": ["a"], "pole": "0"}""", "'pole' is not known: an integral with letters has \"integral_of\", \"from\", \"to\", \"is\", \"antiderivative\", \"for_all\" and \"if\"")]
    // A power with a letter is read in the same way in the function, the ends and the value.
    [InlineData("""{"integral_of": "a^150", "from": "0", "to": "1", "is": "1/2", "for_all": ["a"]}""", "a power is above 100")]
    [InlineData("""{"integral_of": "x", "from": "0", "to": "a^150", "is": "1/2", "for_all": ["a"]}""", "a power is above 100")]
    [InlineData("""{"integral_of": "x", "from": "0", "to": "1", "is": "a^(300/2)", "for_all": ["a"]}""", "a power is above 100")]
    // x is only the variable of the integral.
    [InlineData("""{"integral_of": "x", "from": "0", "to": "x", "is": "1/2", "for_all": ["a"]}""", "'x' is not known here, as this has to be a number. An equation for every x also has \"for_all\": \"x\"")]
    [InlineData("""{"integral_of": "x", "from": "0", "to": "1", "is": "x/2", "for_all": ["a"]}""", "'x' is not known here, as this has to be a number. An equation for every x also has \"for_all\": \"x\"")]
    [InlineData("""{"integral_of": "x", "from": "0", "to": "1", "is": "1/2", "for_all": ["a"], "if": ["x > 0"]}""", "'x' is not known here, as this has to be a number. An equation for every x also has \"for_all\": \"x\"")]
    public void NotRead(string request, string reason)
    {
        var answer = JsonNode.Parse(Claims.Check(request))!;
        Assert.Equal(("declined", reason), (Status(answer), Reason(answer)));
    }

    [Theory]
    [InlineData(25, 25, "unknown")]
    [InlineData(26, 25, "declined")]
    [InlineData(25, 26, "declined")]
    [InlineData(51, 0, "declined")]
    [InlineData(0, 51, "declined")]
    public void ManyFunctions(int withX, int without, string status)
    {
        string Many(int n, string letter) => string.Concat(Enumerable.Range(1, n).Select(k => $" + 0*sin({k}*{letter})"));
        var answer = Ask("a" + Many(withX, "x"), "0", "1", "a" + Many(without, "b"), "a*x");
        Assert.Equal(status, Status(answer));
        if (status == "declined") Assert.Equal("checking this would take too long: it has more than 50 different functions and roots", Reason(answer));
    }

    // ---- without the reader

    private static string WhyNot(Term f, IntegralEnd from, IntegralEnd to, Term value, Term F, string letters, params TermCondition[] conditions)
        => Assert.IsType<Finding.Unknown>(IntegralWithLetters.Is(f, from, to, value, F, letters, conditions)).Reason;

    [Fact]
    public void XIsTheVariableOnly()
    {
        const string NoX = "it is not shown that x has a value here, for all letters and every x from a to b";
        Assert.IsType<Finding.Proved>(IntegralWithLetters.Is(a, 0, 1, a, a * x, "a"));
        Assert.IsType<Finding.Proved>(IntegralWithLetters.Is(a, 0, 1, a, a * x, "ax"));
        Assert.Equal(NoX, WhyNot(a, 0, x, a * x, a * x, "a"));
        Assert.Equal(NoX, WhyNot(a, x, 0, -1 * a * x, a * x, "a"));
        Assert.Equal(NoX, WhyNot(a, 0, 1, a + 0 * x, a * x, "a"));
        // With such a condition F' = f is shown for x above 0 only, and here x goes from -1 to 1.
        Assert.Equal(NoX, WhyNot(x + a - a, -1, 1, 1, x * Sqrt(x * x) / 2, "a", new TermCondition(x, ">", 0)));
        Assert.Equal(NoX, WhyNot(x + a - a, -1, 1, 1, x * Sqrt(x * x) / 2, "ab", new TermCondition(b, "=", Ln(x))));
        // There is no condition x = 1.
        Assert.Throws<ArgumentException>(() => IntegralWithLetters.Is(x, 0, 1, 1, x, "a", new TermCondition(x, "=", 1)));
    }

    [Fact]
    public void ALetterThatIsNotNamed()
    {
        Assert.StartsWith("F' = f is not proved", WhyNot(b, 0, 1, b, b * x, "a"));
        Assert.Equal("it is not shown that b has a value here, for all letters and every x from a to b", WhyNot(a, 0, 1, a + 0 * b, a * x, "a"));
        Assert.Equal("it is not shown that b has a value here, for all letters and every x from a to b", WhyNot(a, b, b, 0, a * x, "a"));
        // b is a in the claim, so there is no b left.
        Assert.Equal("it is not shown that b has a value here, for all letters and every x from a to b", WhyNot(a, b, b, 0, a * x, "ab", new TermCondition(b, "=", a)));
    }

    [Fact]
    public void Limits()
    {
        // Each function needs a letter. There are 52, and x, a, and two others are used.
        Term Many(int n) => Enumerable.Range(1, n).Aggregate((Term)0, (sum, k) => sum + 0 * Exp(k * a));
        Assert.IsType<Finding.Proved>(IntegralWithLetters.Is(a, 0, 1, a + Many(48), a * x, "a"));
        Assert.Equal("it is not shown that it all has a value, as it has too many functions, for all letters and every x from a to b", WhyNot(a, 0, 1, a + Many(49), a * x, "a"));
        var power = Enumerable.Repeat(x + a + b, 40).Aggregate((p, q) => p * q);
        Assert.Equal("the work was stopped before it was shown that all of it has a value, for all letters and every x from a to b", WhyNot(0 / power, 0, 1, 0, 0 / power, "ab", new TermCondition(a, ">", 0), new TermCondition(b, ">", 0)));
    }

    // To put the letters of a product in order takes time. So the limit is reached with fewer products of many letters than of few.
    [Fact]
    public void TheLettersOfAProductAreWork()
    {
        Assert.InRange(HowOften(Power(1), (work, p) => work.Times(p, p)), 900, 1000);
        Assert.InRange(HowOften(Power(20), (work, p) => work.Times(p, p)), 900, 1000);
        Assert.InRange(HowOften(Power(2000), (work, p) => work.Times(p, p)), 10, 50);
        // The longest product of letters counts.
        Assert.InRange(HowOften(Power(2000) + 1, (work, p) => work.Times(p, p)), 2, 13);
        Assert.InRange(HowOften(Power(20), (work, p) => work.Plus(p, p)), 450, 500);
        Assert.InRange(HowOften(Power(2000), (work, p) => work.Plus(p, p)), 20, 100);

        static PolynomialInNames Power(int letters) => Enumerable.Repeat(PolynomialInNames.Letter('a'), letters).Aggregate((p, q) => p * q);

        static int HowOften(PolynomialInNames p, Func<Work, PolynomialInNames, PolynomialInNames> one)
        {
            var (work, times) = (new Work(1000), 0);
            while (!one(work, p).IsZero) times++;
            Assert.True(work.TooMuch);
            return times;
        }
    }

    // Powers of powers of letters: with (a^2)^40 a proof is found, and with (a^100)^100 the work is stopped.
    [Theory]
    [InlineData(2, 40, true)]
    [InlineData(10, 20, true)]
    [InlineData(100, 100, false)]
    [InlineData(50, 100, false)]
    public void LongPowers(int end, int power, bool isShown)
    {
        var answer = Ask("0", $"a^{end}", $"b^{end}", "0", $"0/(x^{power} + 1)", "a > 0;b > 0");
        Assert.Equal(isShown ? null : "the work was stopped before it was shown that all of it has a value, for all letters and every x from a to b", (string?)answer["reason"]);
    }

    [Fact]
    public void WhichLetters()
    {
        const string No = "it is not shown that all of it has a value, as there are more than 49 letters other than x, or one that is not from a to z or from A to Z, for all letters and every x from a to b";
        var all = string.Concat(Enumerable.Range(0, 128).Select(k => (char)k).Where(k => char.IsAsciiLetter(k) && k != 'x'));
        Assert.IsType<Finding.Proved>(IntegralWithLetters.Is(a, 0, 1, a, a * x, "x" + all[^49..]));
        Assert.Equal(No, WhyNot(a, 0, 1, a, a * x, all[^50..]));
        Assert.Equal(No, WhyNot(a, 0, 1, a, a * x, all));
        Assert.Equal(No, WhyNot(Letter('_'), 0, 1, Letter('_'), Letter('_') * x, "_"));
        Assert.Equal(No, WhyNot(Letter('1'), 0, 1, Letter('1'), Letter('1') * x, "1"));
    }

    // arctan(a/a) is a number, though a is not one.
    [Theory]
    [InlineData("arctan(a/a)", "pi/4")]
    [InlineData("arctan(0/a)", "0")]
    [InlineData("arctan((x - a)/(a - x))*x", "-pi*x/4")]
    public void ArctanOfAFractionWithLetters(string left, string right)
    {
        string Equal(string other) => Status(JsonNode.Parse(Claims.Check(new JsonObject { ["left"] = left, ["relation"] = "=", ["right"] = other, ["for_all"] = new JsonArray("x", "a") }.ToJsonString()))!);
        Assert.Equal(("proved", "refuted"), (Equal(right), Equal($"{right} + 10^(-60)")));
    }
}
