//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json.Nodes;
using AngouriMath.Kernel.Json;
using Xunit;

namespace AngouriMath.KernelTests;

/// <summary>What a language model writes and the first readers declined: **, more functions, a list without x, abs in a number, a partial answer, two arguments in one.</summary>
public class WhatAgentsWriteTest
{
    private static (string? Status, string? Reason, string? Claim) Ask(string request)
        => JsonNode.Parse(Claims.Check(request))! is var answer ? ((string?)answer["status"], (string?)answer["reason"], (string?)answer["claim"]) : default;
    private static string? Equal(string left, string right, string forAll = "\"x\"") => Ask($$"""{"left": "{{left}}", "relation": "=", "right": "{{right}}", "for_all": {{forAll}}}""").Status;
    private static string? Compare(string left, string relation, string right) => Ask($$"""{"left": "{{left}}", "relation": "{{relation}}", "right": "{{right}}"}""").Status;
    private static (string? Status, string? Reason, string? Claim) Antiderivative(string F, string f, string forAll = "\"x\"") => Ask($$"""{"antiderivative": "{{F}}", "of": "{{f}}", "for_all": {{forAll}}}""");

    // ---- ** is ^

    [Theory]
    [InlineData("x**3", "x*x*x", "x*3")] [InlineData("x ** 2", "x*x", "2*x")] [InlineData("-x**2", "-(x*x)", "x*x")] [InlineData("2x**2", "2*x*x", "4*x*x")] [InlineData("2*x**2*3", "6*x*x", "2*x^6")]
    [InlineData("x**(-2)", "1/(x*x)", "-x*x")] [InlineData("x**(6/2)", "x*x*x", "abs(x)^3")] [InlineData("e**x", "exp(x)", "e*x")] [InlineData("1/x**2", "1/(x*x)", "x*x")] [InlineData("x**2/2", "x*x/2", "x")]
    [InlineData("(x**2)**3", "x^6", "x^8")] [InlineData("x**(2**3)", "x^8", "x^6")] [InlineData("2**x", "exp(x*ln(2))", "x^2")] [InlineData("x**0.5", "sqrt(x)", "0.5*x")] [InlineData("sin(x)**2", "1 - cos(x)**2", "sin(x*x)")]
    public void TwoStars(string text, string same, string other)
    {
        Assert.Equal(("proved", "refuted"), (Equal(text, same), Equal(text, other)));
        Assert.Equal(Claims.Check($$"""{"left": "{{text.Replace("**", "^")}}", "relation": "=", "right": "x", "for_all": "x"}"""), Claims.Check($$"""{"left": "{{text}}", "relation": "=", "right": "x", "for_all": "x"}"""));
    }

    // 2**3**2 is 512 in Python. Here a power of a power needs brackets, as 2^3^2 does. And two stars with a space between them are none.
    [Theory]
    [InlineData("2**3**2", "a power of a power needs brackets")] [InlineData("2^3**2", "a power of a power needs brackets")] [InlineData("2**3^2", "a power of a power needs brackets")]
    [InlineData("2**(1/2)**2", "a power of a power needs brackets")] [InlineData("x* *2", "'*' was not expected at position 4 of 'x* *2'")] [InlineData("x***2", "'*' was not expected at position 4 of 'x***2'")]
    [InlineData("x**", "'x**' ends too early")] [InlineData("**x", "'*' was not expected at position 1 of '**x'")] [InlineData("x**-1", "'-' was not expected at position 4 of 'x**-1'")] [InlineData("x^*2", "'*' was not expected at position 3 of 'x^*2'")]
    public void NotAPower(string text, string reason) => Assert.Equal(("declined", reason, null), Ask($$"""{"left": "{{text}}", "relation": "=", "right": "x", "for_all": "x"}"""));

    [Fact] public void TwoStarsInPolynomialsAndRoots()
    {
        Assert.Equal(("proved", null, "the complex roots of x^2 - 5 = 0 are exactly: 0 + sqrt(5); 0 - sqrt(5)"), Ask("""{"polynomial": "x**2 - 5", "over": "complex", "roots": ["5/sqrt(5)", "sqrt(5)**3/(-5)"]}"""));
        Assert.Equal("proved", Ask("""{"polynomial": "x**2 - a**2", "over": "complex", "roots": ["a", "-a**2/a"], "if": ["a != 0"]}""").Status);
        Assert.Equal("refuted", Ask("""{"polynomial": "x**2 - 5", "over": "complex", "roots": ["5/2"]}""").Status);
    }

    // ---- functions

    // Each with what it is, and with what a slip in its definition would make of it.
    [Theory]
    [InlineData("cot(x)", "1/tan(x)", "tan(x)")] [InlineData("cot(x)", "cos(x)/sin(x)", "1/sin(x)")] [InlineData("sec(x)", "1/cos(x)", "1/sin(x)")] [InlineData("csc(x)", "1/sin(x)", "1/cos(x)")]
    [InlineData("sec(x)^2", "1 + tan(x)^2", "tan(x)^2 - 1")] [InlineData("csc(x)^2 - cot(x)^2", "1", "-1")]
    [InlineData("sinh(x)", "(e^x - e^(-x))/2", "(e^x + e^(-x))/2")] [InlineData("cosh(x)", "(e^x + e^(-x))/2", "e^x/2")] [InlineData("cosh(x)^2 - sinh(x)^2", "1", "-1")]
    [InlineData("tanh(x)", "sinh(x)/cosh(x)", "cosh(x)/sinh(x)")] [InlineData("tanh(x)", "1 - 2/(e^(2x) + 1)", "tan(x)")] [InlineData("coth(x)", "1/tanh(x)", "tanh(x)")]
    [InlineData("sech(x)", "1/cosh(x)", "1/sinh(x)")] [InlineData("csch(x)", "1/sinh(x)", "1/cosh(x)")] [InlineData("sinh(2x)", "2*sinh(x)*cosh(x)", "2*sinh(x)")] [InlineData("sinh(-x)", "-sinh(x)", "sinh(x)")] [InlineData("cosh(-x)", "cosh(x)", "-cosh(x)")]
    [InlineData("arcsinh(x)", "ln(x + sqrt(x^2 + 1))", "1/sinh(x)")] [InlineData("arccosh(x)", "ln(x + sqrt(x^2 - 1))", "-ln(x + sqrt(x^2 - 1))")] [InlineData("arctanh(x)", "ln((1 + x)/(1 - x))/2", "ln((1 - x)/(1 + x))/2")]
    [InlineData("sinh(arcsinh(x))", "x", "abs(x)")] [InlineData("cosh(arccosh(x))", "x", "-x")]
    public void Functions(string text, string same, string other) => Assert.Equal(("proved", "refuted"), (Equal(text, same), Equal(text, other)));

    // Where a function has no value, nothing is proved for it: with 1 for each it would be.
    [Theory]
    [InlineData("cot(0)")] [InlineData("csc(0)")] [InlineData("sec(pi/2)")] [InlineData("coth(0)")] [InlineData("csch(0)")] [InlineData("arccosh(1/2)")] [InlineData("arccosh(-2)")] [InlineData("arccosh(-1)")] [InlineData("arctanh(2)")] [InlineData("arctanh(-2)")] [InlineData("arctanh(-1)")]
    public void NoValue(string text) => Assert.Equal("unknown", Compare($"({text})/({text})", "=", "1"));

    // 1/tan(pi/2) has no value.
    [Fact] public void TheCotangentOfARightAngle() => Assert.Equal(("proved", "unknown"), (Compare("cot(pi/2)", "=", "0"), Compare("1/tan(pi/2)", "=", "0")));

    [Theory]
    [InlineData("sinh(1)", "1.17520119364380145688")] [InlineData("cosh(1)", "1.54308063481524377848")] [InlineData("tanh(1)", "0.76159415595576488812")] [InlineData("coth(1)", "1.31303528549933130364")] [InlineData("sech(1)", "0.64805427366388539957")] [InlineData("csch(1)", "0.85091812823932154513")]
    [InlineData("cot(1)", "0.64209261593433070301")] [InlineData("sec(1)", "1.85081571768092561791")] [InlineData("csc(1)", "1.18839510577812121626")] [InlineData("sinh(-1)", "-1.17520119364380145688")]
    [InlineData("arcsinh(2)", "1.44363547517881034249")] [InlineData("arcsinh(-2)", "-1.44363547517881034249")] [InlineData("arccosh(2)", "1.31695789692481670862")] [InlineData("arctanh(1/2)", "0.54930614433405484570")] [InlineData("arctanh(-1/2)", "-0.54930614433405484570")]
    [InlineData("abs(-pi)", "3.14159265358979323846")] [InlineData("abs(1/3 - 1/2)*6", "1")]
    public void Values(string text, string number)
    {
        Assert.Equal("proved", Compare($"{text} - ({number})", ">", "-10^(-19)"));
        Assert.Equal("proved", Compare($"{text} - ({number})", "<", "10^(-19)"));
    }

    [Fact] public void TheClaimSaysHowItWasRead() => Assert.Equal(
        ("proved", null, "for every real x for which both sides have a value: (exp(x) - exp(-x))/(exp(x) + exp(-x)) = (exp(x) - exp(-x))/2/((exp(x) + exp(-x))/2)"), Ask("""{"left": "tanh(x)", "relation": "=", "right": "sinh(x)/cosh(x)", "for_all": "x"}"""));

    [Theory]
    [InlineData("ln(cosh(x))", "tanh(x)", "coth(x)")] [InlineData("ln(abs(sinh(x)))", "coth(x)", "tanh(x)")] [InlineData("arcsinh(x)", "1/sqrt(1 + x^2)", "-1/sqrt(1 + x^2)")] [InlineData("arctanh(x)", "1/(1 - x^2)", "1/(1 + x^2)")] [InlineData("arccosh(x)", "1/sqrt(x^2 - 1)", "-1/sqrt(x^2 - 1)")]
    [InlineData("-cot(x)", "csc(x)**2", "-csc(x)**2")] [InlineData("sec(x)", "sec(x)*tan(x)", "sec(x)")] [InlineData("ln(abs(csc(x) - cot(x)))", "csc(x)", "sec(x)")]
    public void Antiderivatives(string F, string f, string other) => Assert.Equal(("proved", "refuted"), (Antiderivative(F, f).Status, Antiderivative(F, other).Status));

    // A function without brackets, and the ways to write a power of a function or its inverse, are not read. In sinh^-1(x) it could be either.
    [Theory]
    [InlineData("tanh x")] [InlineData("tanhx")] [InlineData("sinh^2(x)")] [InlineData("sinh**2(x)")] [InlineData("sinh2(x)")] [InlineData("sinh^-1(x)")] [InlineData("sinh^(-1)(x)")] [InlineData("sec-1")] [InlineData("sec - 1")] [InlineData("sec^2 x")] [InlineData("cot")] [InlineData("cos h(x)")]
    [InlineData("xcosh(x)")] [InlineData("cosh(x)sinh(x)")] [InlineData("Sinh(x)")] [InlineData("arcsinh^2(x)")] [InlineData("arc sinh(x)")] [InlineData("tanh(x")] [InlineData("abs x")] [InlineData("|x|")]
    public void NotAFunction(string text) => Assert.Equal("declined", Equal(text, text));

    [Theory]
    [InlineData("arccot(x)", "'arccot' is not read, as its values below 0 differ between books: write arctan(1/x), or pi/2 - arctan(x)")]
    [InlineData("arcsec(x)", "'arcsec' is not read, as its values below 0 differ between books: write arccos(1/x) for arcsec(x), and arcsin(1/x) for arccsc(x)")]
    [InlineData("sign(x)", "'sign' is not read, as many take 0 for sign(0): write x/abs(x), which has no value for x = 0")]
    [InlineData("sgn", "'sgn' is not read, as many take 0 for sgn(0): write x/abs(x), which has no value for x = 0")]
    public void MoreThanOneMeaning(string text, string reason) => Assert.Equal(("declined", reason, null), Ask($$"""{"left": "{{text}}", "relation": "=", "right": "x", "for_all": "x"}"""));

    // ---- other names of the inverse functions

    [Theory]
    [InlineData("asin", "arcsin")] [InlineData("acos", "arccos")] [InlineData("atan", "arctan")]
    [InlineData("asinh", "arcsinh")] [InlineData("acosh", "arccosh")] [InlineData("atanh", "arctanh")] [InlineData("acoth", "arccoth")] [InlineData("asech", "arcsech")] [InlineData("acsch", "arccsch")]
    [InlineData("arsinh", "arcsinh")] [InlineData("arcosh", "arccosh")] [InlineData("artanh", "arctanh")] [InlineData("arcoth", "arccoth")] [InlineData("arsech", "arcsech")] [InlineData("arcsch", "arccsch")]
    public void AnotherName(string name, string same)
    {
        string Asked(string name) => Claims.Check($$"""{"antiderivative": "b*{{name}}(x/3) + x", "of": "{{name}}(x)^2", "for_all": ["x", "b"]}""");
        Assert.Equal(Asked(same), Asked(name));
        Assert.DoesNotContain("declined", Asked(name));
        // Next to a letter a, a*sin could be meant. The claim says that it is not.
        string? Claim(string name) => Ask($$"""{"left": "a*{{name}}(x)", "relation": "=", "right": "x", "for_all": ["x", "a"]}""").Claim;
        Assert.Equal(Claim(same) + (name.StartsWith("ar") ? "" : $". Here a name such as {name} is {same}, and not a*{name[1..]}"), Claim(name));
        Assert.Equal("declined", Equal($"{name} x", "x"));
    }

    [Theory]
    [InlineData("arccoth", "coth")] [InlineData("arcsech", "sech")] [InlineData("arccsch", "csch")]
    public void TheInversesOfCothSechAndCsch(string inverse, string of) => Assert.Equal("proved", Equal($"{of}({inverse}(x))", "x"));

    // The numbers are from mpmath. arccsch and arccoth are below 0 for x below 0.
    [Theory]
    [InlineData("arccoth(2)", "0.54930614433405484570")] [InlineData("arccoth(-2)", "-0.54930614433405484570")] [InlineData("arcsech(1/2)", "1.31695789692481670863")]
    [InlineData("arccsch(2)", "0.48121182505960344750")] [InlineData("arccsch(-1/2)", "-1.44363547517881034249")]
    public void ValuesOfInverses(string text, string number) => Values(text, number);

    [Theory]
    [InlineData("arccoth(1/2)")] [InlineData("arccoth(1)")] [InlineData("arccoth(-1)")] [InlineData("arccoth(0)")] [InlineData("arcsech(2)")] [InlineData("arcsech(0)")] [InlineData("arcsech(-1/2)")] [InlineData("arccsch(0)")]
    public void NoValueOfAnInverse(string text) => Assert.NotEqual("proved", Compare($"({text})/({text})", "=", "1"));

    [Theory]
    [InlineData("acoth(x)", "1/(1 - x^2)", "1/(1 + x^2)")] [InlineData("asech(x)", "-1/(x^2*sqrt(1/x^2 - 1))", "1/(x^2*sqrt(1/x^2 - 1))")] [InlineData("acsch(x)", "-1/(abs(x)*sqrt(1 + x^2))", "-1/(x*sqrt(1 + x^2))")]
    [InlineData("asin(x)", "1/sqrt(1 - x^2)", "-1/sqrt(1 - x^2)")] [InlineData("acos(x)", "-1/sqrt(1 - x^2)", "1/sqrt(1 - x^2)")] [InlineData("atan(x)", "1/(1 + x^2)", "1/(1 - x^2)")]
    public void AntiderivativesWithInverses(string F, string f, string other) => Antiderivatives(F, f, other);

    // Books differ on these, whatever the name.
    [Theory]
    [InlineData("acot", "write arctan(1/x), or pi/2 - arctan(x)")] [InlineData("asec", "write arccos(1/x) for arcsec(x), and arcsin(1/x) for arccsc(x)")] [InlineData("acsc", "write arccos(1/x) for arcsec(x), and arcsin(1/x) for arccsc(x)")]
    public void StillNotRead(string name, string instead) => MoreThanOneMeaning($"{name}(x)", $"'{name}' is not read, as its values below 0 differ between books: {instead}");

    // ---- a list without x

    [Theory]
    [InlineData("sin(t)^2", "1 - cos(t)^2", "sin(t)", """["t"]""", "t")] [InlineData("(a + b)^2", "a^2 + 2a*b + b^2", "a^2 + b^2", """["a", "b"]""", "a, b")] [InlineData("(a - x)*(a + x)", "a^2 - x^2", "x^2 - a^2", """["a"]""", "a")]
    [InlineData("a*x", "x*a", "x/a", """["a", "x"]""", "a")] [InlineData("tan(2)", "sin(2)/cos(2)", "sin(2)", "[]", null)] [InlineData("2x", "x + x", "x^2", "[]", null)]
    public void WithoutX(string left, string same, string other, string forAll, string? letters)
    {
        Assert.Equal(("proved", "refuted"), (Equal(left, same, forAll), Equal(left, other, forAll)));
        Assert.StartsWith($"for every real {(letters is null ? "x" : $"x, {letters}")} for which", Ask($$"""{"left": "{{left}}", "relation": "=", "right": "{{same}}", "for_all": {{forAll}}}""").Claim);
    }

    // The derivative is by x. For a, a^2/2 fits a, and by x it does not: that would be refuted, though it may be what was meant.
    [Theory]
    [InlineData("""["a"]""")] [InlineData("""["a", "x"]""")] [InlineData("[]")]
    public void ADerivativeNeedsX(string forAll) => Assert.Equal(
        ("declined", "a list for \"for_all\" has to begin with \"x\", as in [\"x\", \"a\", \"b\"], as the derivative is by x: if your variable has another name, write x for it", null), Antiderivative("a^2/2", "a", forAll));

    [Theory]
    [InlineData("t + y", """["t"]""")] [InlineData("t", """["t", "t"]""")] [InlineData("t", """["t", "x", "x"]""")] [InlineData("t", """["t", "i"]""")] [InlineData("t", "[]")] [InlineData("t", "\"t\"")]
    public void OtherLettersAreStillNotRead(string text, string forAll) => Assert.Equal("declined", Equal(text, text, forAll));

    // ---- abs in a number

    [Theory]
    [InlineData("abs(3 - 5)", "=", "2")] [InlineData("abs(-pi)", "=", "pi")] [InlineData("abs(sin(4))", "=", "-sin(4)")] [InlineData("abs(1 - sqrt(2))", "=", "sqrt(2) - 1")] [InlineData("abs(-2)**3", ">", "7")]
    public void AbsOfANumber(string left, string relation, string right)
    {
        Assert.Equal("proved", Compare(left, relation, right));
        Assert.Equal("refuted", Compare($"-{left}", relation, right));
    }

    // However a whole power is written.
    [Theory]
    [InlineData("(-2)**2.0", "4")] [InlineData("(1 - 3)**(4/2)", "4")] [InlineData("(-pi)**(6/2)", "-pi**3")] [InlineData("(-2)**(-4/4)", "-1/2")] [InlineData("2**(200/2)", "2**100")]
    public void AWholePowerOfANumber(string left, string right)
    {
        Assert.Equal("proved", Compare(left, "=", right));
        Assert.Equal("refuted", Compare(left, "=", $"-({right})"));
    }

    [Theory]
    [InlineData("1/x", "-e", "-1", "ln(abs(-1)) - ln(abs(-e))", "ln(abs(-e)) - ln(abs(-1))", "ln(abs(x))")] [InlineData("x", "0", "abs(-2)", "abs(-2)", "-abs(-2)", "x**2/2")] [InlineData("tanh(x)", "0", "1", "ln(cosh(1))", "ln(sinh(1))", "ln(cosh(x))")]
    public void AbsInAnIntegral(string f, string from, string to, string value, string other, string F)
        => Assert.Equal(("proved", "refuted"), (Integral(f, from, to, value, F), Integral(f, from, to, other, F)));
    private static string? Integral(string f, string from, string to, string value, string F) => Ask($$"""{"integral_of": "{{f}}", "from": "{{from}}", "to": "{{to}}", "is": "{{value}}", "antiderivative": "{{F}}"}""").Status;

    // ---- partial answers

    [Theory]
    [InlineData("ln(x)", "1/x", "\"x\"", "x = -2")] [InlineData("-4*ln(tan(x/2))", "-4/sin(x)", "\"x\"", "x = -2")] [InlineData("ln(x - 3)", "1/(x - 3)", "\"x\"", "x = 2")] [InlineData("x^3/x/2", "x", "\"x\"", "x = 0")]
    [InlineData("arctan(x*sqrt(a))/sqrt(a)", "1/(1 + a*x^2)", """["x", "a"]""", "x = 2, a = -1")] [InlineData("sin(a*x)/a", "cos(a*x)", """["x", "a"]""", null)] [InlineData("ln(x + 50)", "1/(x + 50)", "\"x\"", "x = -101/2")] [InlineData("ln(50 - b) + a*x", "a", """["x", "a", "b"]""", "x = 2, a = 1/100, b = 100")] [InlineData("(x + a)^0*x", "1", """["x", "a"]""", "x = 2, a = -2")]
    [InlineData("coth(e^x)", "-e^x*csch(e^x)^2", "\"x\"", null)] [InlineData("1/(e^x + 10^(-30) - e^x)", "0", "\"x\"", null)]    // F is large or small for some x, and has a value for each
    // The part without a value is inside of another one. It needs more bits. It is a logarithm of 0. A root of 0 has a value.
    [InlineData("x + 0*exp(ln(x))", "1", "\"x\"", "x = -2")] [InlineData("x + 0*sin(ln(x))", "1", "\"x\"", "x = -2")] [InlineData("x + 0*cos(ln(x))", "1", "\"x\"", "x = -2")] [InlineData("x + 0*arctan(ln(x))", "1", "\"x\"", "x = -2")]
    [InlineData("x + 0*sqrt(sqrt(x))", "1", "\"x\"", "x = -2")] [InlineData("x + 0*ln(5 + sqrt(x))", "1", "\"x\"", "x = -2")] [InlineData("x + 0*ln(x^2)", "1", "\"x\"", "x = 0")]
    [InlineData("x + 0*sqrt(x - 2 + sqrt(2)*x - sqrt(2)*x - 10^(-40))", "1", "\"x\"", "x = 2")] [InlineData("x + 0*(sqrt((x - 1)^2) + abs(exp(x) - e))", "1", "\"x\"", null)]
    // F has a value for each x here, or for x = 1. The enclosures do not show it.
    [InlineData("abs(exp(x) - e)**2/2", "exp(x)*(exp(x) - e)", "\"x\"", null)] [InlineData("ln(1 - tanh(50*x))", "-50*(1 + tanh(50*x))", "\"x\"", null)] [InlineData("x + 0*exp(exp(x))", "1", "\"x\"", null)]
    [InlineData("arcsinh(-exp(1/x))", "exp(1/x)/(x**2*sqrt(1 + exp(2/x)))", "\"x\"", null)] [InlineData("2/3*(e*x - e)**(3/2)/e", "sqrt(e)*sqrt(x - 1)", "\"x\"", null)]
    [InlineData("ln(abs(x))", "1/x", "\"x\"", null)] [InlineData("x*ln(x) - x", "ln(x)", "\"x\"", null)] [InlineData("2/3*x*sqrt(x)", "sqrt(x)", "\"x\"", null)]
    public void WhereFHasNoValue(string F, string f, string forAll, string? example)
    {
        var (status, reason, claim) = Antiderivative(F, f, forAll);
        Assert.Equal(("proved", null), (status, reason));
        Assert.EndsWith(example is null ? "have a value: F' = f" : $"have a value: F' = f. For {example}, f has a value and F has none", claim);
    }

    [Theory]
    [InlineData("ln(x)", "2/x", "refuted")] [InlineData("ln(x) + 10^(-99)*10^(-99)*10^(-99)*10^(-99)*arctan(x)", "1/x", "unknown")]
    public void OnlyWhatIsProvedSaysSo(string F, string f, string status)
    {
        var answer = Antiderivative(F, f);
        Assert.Equal(status, answer.Status);
        Assert.EndsWith("have a value: F' = f", answer.Claim);
    }

    // ---- two arguments in one

    [Theory]
    [InlineData("""{"antiderivative": "ln(x)</antiderivative>\n<parameter name=\"of\">1/x", "for_all": ["x"]}""", "antiderivative")]
    [InlineData("""{"antiderivative": "ln(x)</antiderivative>\n<parameter name=\"of\">1/x</parameter>\n<parameter name=\"for_all\">[\"x\"]"}""", "antiderivative")]
    [InlineData("""{"antiderivative": "ln(x)</antiderivative><of>1/x", "for_all": ["x"]}""", "antiderivative")]
    [InlineData("""{"left": "x", "relation": "=</relation><parameter name=\"right\">x", "for_all": "x"}""", "relation")]
    [InlineData("""{"polynomial": "x</polynomial><parameter name=\"over\">real", "roots": ["0"]}""", "polynomial")]
    public void TwoArgumentsInOne(string request, string name)
        => Assert.Equal(("declined", $"\"{name}\" has '</' in it, so it seems to hold the next argument too: send each argument by itself", null), Ask(request));

    [Theory]
    [InlineData("<")] [InlineData("<=")]
    public void ARelationIsNoSuchThing(string relation) => Assert.Equal("proved", Compare("1/3", relation, "1/2"));
}
