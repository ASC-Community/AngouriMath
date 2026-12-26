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

namespace AngouriMath.KernelTests;

public class ClaimsTest
{
    private static void Answers(string expected, string polynomial, string over, params string[] roots)
    {
        var request = new JsonObject { ["polynomial"] = polynomial, ["over"] = over, ["roots"] = new JsonArray([.. roots.Select(root => JsonValue.Create(root))]) };
        Assert.Equal(expected, Claims.Check(request.ToJsonString()));
    }

    private static void Proved(string claim, string polynomial, string over, params string[] roots) => Answers($$"""{"status":"proved","claim":"{{claim}}"}""", polynomial, over, roots);
    private static void Refuted(string reason, string claim, string polynomial, string over, params string[] roots) => Answers($$"""{"status":"refuted","reason":"{{reason}}","claim":"{{claim}}"}""", polynomial, over, roots);
    private static void Declined(string reason, string polynomial, string over, params string[] roots) => Answers($$"""{"status":"declined","reason":"{{reason}}"}""", polynomial, over, roots);

    // ---- whole requests, as they are written

    [Fact] public void TheRealRootOfXCubedMinus2() => Assert.Equal(
        """{"status":"proved","claim":"the real roots of x^3 - 2 = 0 are exactly: one in (1, 2)"}""",
        Claims.Check("""{"polynomial": "x^3 - 2", "over": "real", "roots": ["(1, 2)"]}"""));
    [Fact] public void ItIsNotTheOnlyComplexRootOfXCubedMinus1() => Assert.Equal(
        """{"status":"refuted","reason":"there are 3 different roots, and 1 are given","claim":"the complex roots of x^3 - 1 = 0 are exactly: 1"}""",
        Claims.Check("""{"polynomial": "x^3 - 1", "over": "complex", "roots": ["1"]}"""));

    // ---- roots

    [Fact] public void ComplexRoots() => Proved("the complex roots of x^3 - 1 = 0 are exactly: 1; -1/2 + sqrt(-3/4); -1/2 - sqrt(-3/4)", "x^3 - 1", "complex", "1", "(-1 + sqrt(-3))/2", "-1/2 - i*sqrt(3)/2");
    [Fact] public void SquareRoots() => Proved("the real roots of x^2 - 2*x - 7 = 0 are exactly: 1 + sqrt(8); 1 - sqrt(8)", "x^2 - 2x - 7", "real", "1 + 2sqrt(2)", "1 - sqrt(8)");
    [Fact] public void NoRealRoots() => Proved("x^2 + 1 = 0 has no real roots", "x^2 + 1", "real");
    [Fact] public void AFractionNextToAnInterval() => Proved("the real roots of x^4 - 2*x = 0 are exactly: 0; one in (5/4, 13/10)", "x(x^3 - 2)".Replace("x(", "x*("), "real", "0", "(1.25, 1.3)");
    // (x^2 - 2)(x^3 - 2): the square roots of 2 and its cube root, which is about 1.26.
    [Fact] public void SquareRootsNextToAnInterval() => Proved("the real roots of x^5 - 2*x^3 - 2*x^2 + 4 = 0 are exactly: 0 + sqrt(2); 0 - sqrt(2); one in (5/4, 13/10)", "(x^2 - 2)*(x^3 - 2)", "real", "sqrt(2)", "-sqrt(2)", "(5/4, 1.3)");
    [Fact] public void ASquareRootInTheInterval() => Refuted("0 + sqrt(2) is in (1, 2), so a root is given twice", "the real roots of x^2 - 2 = 0 are exactly: 0 + sqrt(2); one in (1, 2)", "x^2 - 2", "real", "sqrt(2)", "(1, 2)");
    [Fact] public void ANumberThatIsNotRealNextToAnInterval() => Refuted("0 + sqrt(-1) is not real", "the real roots of x^3 + x = 0 are exactly: 0 + sqrt(-1); one in (-1, 1)", "x^3 + x", "real", "i", "(-1, 1)");
    [Fact] public void AnIntervalWithTheSameEnds() => Proved("the real roots of x^2 - x = 0 are exactly: 1; 0", "x^2 - x", "real", "(1, 1)", "0");
    [Fact] public void TheZeroPolynomial() => Refuted("every number is a root of the zero polynomial", "the complex roots of 0 = 0 are exactly: 0", "x - x", "complex", "0");
    [Fact] public void ANumberThatIsNotARoot() => Refuted("2 is not a root", "the real roots of x - 1 = 0 are exactly: 2", "x - 1", "real", "2");

    // ---- how a polynomial is read: each text is the polynomial it names, and the claim says so

    [Theory]
    [InlineData("-x^2 + 4", "-x^2 + 4")]                 // the power goes before the minus
    [InlineData("2x^2 - 8", "2*x^2 - 8")]
    [InlineData("(x - 2)(x + 2)", null)]                  // no sign between brackets
    [InlineData("(x - 2)*(x + 2)", "x^2 - 4")]
    [InlineData("2(x - 2)*(x + 2)", "2*x^2 - 8")]
    [InlineData("x*x/2 - 2", "1/2*x^2 - 2")]
    [InlineData("x^2/2/2 - 1", "1/4*x^2 - 1")]            // from the left
    [InlineData("4 - 2 - 2 + x^2 - 4", "x^2 - 4")]
    [InlineData("x^2 + -4", "x^2 - 4")]
    [InlineData("x^2 - -x - x - 4", "x^2 - 4")]
    [InlineData("x^2 - --4", null)]
    [InlineData("x^2 + 2*-2", "x^2 - 4")]
    [InlineData("x^2 + 8/-2", "x^2 - 4")]
    [InlineData("x^2 + 2*--2", null)]
    [InlineData("0.25x^2 - 1", "1/4*x^2 - 1")]
    [InlineData("(2*x)^2/4 - 2^2", "x^2 - 4")]
    [InlineData("x^2 - 4x^0", "x^2 - 4")]
    [InlineData("x^2 - 4*0^0", null)]                     // 0^0 has no value
    [InlineData("x^2 - 4(x - x)^0", null)]
    [InlineData("x^2 - 0.3(3)", null)]                    // 1/3 or 0.3*3
    [InlineData("1/2x^2 - 2", null)]                      // (1/2) x^2 or 1/(2 x^2)
    [InlineData("2^2x - 8", null)]                        // (2^2) x or 2^(2x)
    [InlineData("x2 - 4", null)]
    [InlineData("x^2^1 - 4", null)]
    [InlineData("x^2.5 - 4", null)]
    [InlineData("x^(2) - 4", "x^2 - 4")]
    [InlineData("x^2 - 2^(-2)*16", "x^2 - 4")]
    [InlineData("x^2 - 0^(-1)", null)]
    [InlineData("x^(-2) - 4", null)]
    [InlineData("x^-2 - 4", null)]
    [InlineData("x^(1/2) - 4", null)]
    [InlineData("4^(1.5) - x", null)]
    [InlineData("x^(1 + 1) - 4", null)]
    [InlineData("x^(2 - 4", null)]
    [InlineData("x^2/x - 4", null)]
    [InlineData("1/x - 4", null)]
    [InlineData("x^2 - 4/0", null)]
    [InlineData("x^2 - 4/(x - x)", null)]
    [InlineData("x^2 - 4)", null)]
    [InlineData("(x^2 - 4", null)]
    [InlineData("x^2 - 4 = 0", null)]
    [InlineData("x^2 -", null)]
    [InlineData("", null)]
    [InlineData("x^2 - 4.", null)]
    [InlineData("x^2 - 4. 0", null)]
    [InlineData("x^2 - 4 .0", null)]
    [InlineData("x^2 - 4\0 + 1", null)]
    [InlineData("\0", null)]
    [InlineData("x^2 - (7^100)^8", null)]
    [InlineData("x^2 - 7^99*7^99*7^99*7^99*7^99*7^99*7^99*7^99", null)]
    [InlineData("x^2 - sqrt(16)", null)]
    [InlineData("x^101", null)]
    [InlineData("x + 1^99999999999", null)]
    [InlineData("(x^50)*(x^51)", null)]
    [InlineData("((9^100)^100)^100 + x", null)]
    public void Reading(string text, string? polynomial)
    {
        var answer = JsonNode.Parse(Claims.Check(new JsonObject { ["polynomial"] = text, ["over"] = "real", ["roots"] = new JsonArray("2", "-2") }.ToJsonString()))!;
        if (polynomial is null) Assert.Equal("declined", (string?)answer["status"]);
        else Assert.Equal(($"the real roots of {polynomial} = 0 are exactly: 2; -2", "proved"), ((string?)answer["claim"], (string?)answer["status"]));
    }

    // ---- how a root is read. Each line: the text, and the number c + sqrt(r) or c - sqrt(r) it names

    [Theory]
    [InlineData("i", "0 + sqrt(-1)")]
    [InlineData("-2i", "0 - sqrt(-4)")]
    [InlineData("i*i", "-1")]
    [InlineData("sqrt(-4)", "0 + sqrt(-4)")]
    [InlineData("sqrt(-2)*sqrt(-2)", "-2")]
    [InlineData("sqrt(-2)*sqrt(-8)", "-4")]               // i sqrt(2) times 2 i sqrt(2)
    [InlineData("sqrt(2)*sqrt(8)", "4")]
    [InlineData("sqrt(9/4)", "3/2")]
    [InlineData("1/sqrt(2)", "0 + sqrt(1/2)")]
    [InlineData("1/i", "0 - sqrt(-1)")]
    [InlineData("i^(-3)", "0 + sqrt(-1)")]
    [InlineData("-1/2 + i * -1/2 * sqrt(3)", "-1/2 - sqrt(-3/4)")]
    [InlineData("1/(1 + sqrt(2))", "-1 + sqrt(2)")]
    [InlineData("(1 + sqrt(5))^2/4", "3/2 + sqrt(5/4)")]
    [InlineData("sqrt(2) - sqrt(2) + 3", "3")]
    [InlineData("sqrt(2) + sqrt(8)", "0 + sqrt(18)")]
    [InlineData("(1 + sqrt(8))*(1 + sqrt(2))", "5 + sqrt(18)")]
    [InlineData("sqrt(2) + sqrt(3)", null)]
    [InlineData("sqrt(2)*sqrt(3)", "0 + sqrt(6)")]
    [InlineData("sqrt(-2)*sqrt(3)", "0 + sqrt(-6)")]
    [InlineData("sqrt(-2)*sqrt(-3)", "0 - sqrt(6)")]
    [InlineData("-sqrt(-2)*sqrt(-3)*2", "0 + sqrt(24)")]
    [InlineData("i/sqrt(3)", "0 + sqrt(-1/3)")]
    [InlineData("(1 + sqrt(2))*sqrt(3)", null)]
    [InlineData("i*sqrt(3)", "0 + sqrt(-3)")]
    [InlineData("sqrt(1 + sqrt(2))", null)]
    [InlineData("1/(sqrt(2) - sqrt(2))", null)]
    [InlineData("x", null)]
    [InlineData("pi", null)]
    [InlineData("sqrt 2", null)]
    [InlineData("i(2)", null)]
    [InlineData("5^0", "1")]
    [InlineData("0^0", null)]
    [InlineData("(sqrt(2) - sqrt(2))^0", null)]
    [InlineData("1.41", "141/100")]
    [InlineData("1. 41", null)]
    [InlineData("1\0 + 5", null)]
    public void ReadingARoot(string text, string? number)
    {
        var answer = JsonNode.Parse(Claims.Check(new JsonObject { ["polynomial"] = "x", ["over"] = "complex", ["roots"] = new JsonArray(text) }.ToJsonString()))!;
        if (number is null) Assert.Equal("declined", (string?)answer["status"]);
        else Assert.Equal($"the complex roots of x = 0 are exactly: {number}", (string?)answer["claim"]);
    }

    // ---- requests that cannot be read

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"polynomial": "x", "over": "real"}""")]
    [InlineData("""{"polynomial": "\ud800", "over": "real", "roots": []}""")]
    [InlineData("""{"polynomial": "x", "over": "\ud800", "roots": []}""")]
    [InlineData("""{"polynomial": "x", "over": "real", "roots": ["\udc00"]}""")]
    [InlineData("""{"\ud800": "x", "over": "real", "roots": []}""")]
    [InlineData("""{"polynomial": "x", "over": "real", "roots": "0"}""")]
    [InlineData("""{"polynomial": "x", "over": "real", "roots": [0]}""")]
    [InlineData("""{"polynomial": "x", "over": "real", "roots": [null]}""")]
    [InlineData("""{"polynomial": "x", "over": "rational", "roots": ["0"]}""")]
    [InlineData("""{"polynomial": "x", "roots": ["0"]}""")]
    [InlineData("""{"polynomial": "x", "over": "real", "roots": ["0"], "assuming": "x > 0"}""")]
    [InlineData("""{"polynomial": "x", "polynomial": "x - 1", "over": "real", "roots": ["1"]}""")]
    [InlineData("""{"polynomial": "x", "over": "real", "roots": ["(-1, 1"]}""")]
    [InlineData("""{"polynomial": "x", "over": "real", "roots": ["(-1, 1, 2)"]}""")]
    [InlineData("""{"polynomial": "x", "over": "real", "roots": ["[-1, 1]"]}""")]
    [InlineData("""{"polynomial": "x", "over": "complex", "roots": ["(-1, 1)"]}""")]
    [InlineData("""{"polynomial": "x^2 - 2", "over": "real", "roots": ["(-2, -1)", "(1, sqrt(5))"]}""")]
    public void NotRead(string request) => Assert.Equal("declined", (string?)JsonNode.Parse(Claims.Check(request))!["status"]);

    [Fact] public void HalfOfASurrogatePair() => NotRead("{\"polynomial\": \"\ud800\", \"over\": \"real\", \"roots\": []}");

    // ---- a short text can ask for hours of work

    private const string TooLong = "checking this would take too long: the degree is too high for numbers of this length";
    [Fact] public void AHighDegreeWithLongNumbers() => Declined(TooLong, "x^100 + (7^100)^5*x^99 + x^50 + 1", "real");
    // Each denominator is short enough, but the common one has about 40 times as many digits. Without the limit it takes some ten seconds.
    [Fact] public void AHighDegreeWithManyDenominators() => Declined(TooLong, string.Join(" + ", Enumerable.Range(1, 40).Select(k => $"x^{k}/{1125899906842624 + k}")), "real");
    [Fact] public void ARootWithLongNumbers() => Declined(TooLong, "x^100 - 2", "real", "(1, (7^100)^6/(7^100)^6*(1 + 1/7^100)^6)");
    [Fact] public void ALongRootNextToAnInterval() => Declined(TooLong, "x^100 - 2", "real", "(1, 2)", "(7^100)^6/(7^100)^6*(1 + 1/7^100)^6");
    [Fact] public void AHighDegreeWithShortNumbers() => Proved("the real roots of x^100 - 2 = 0 are exactly: one in (-2, -1); one in (1, 2)", "x^100 - 2", "real", "(-2, -1)", "(1, 2)");

    // ---- a root that is written twice is one root, and the claim must not read as if there were two

    [Fact] public void ARootTwice() => Proved("the real roots of x^3 - 4*x^2 + 5*x - 2 = 0 are exactly: 1; 2", "(x - 1)^2*(x - 2)", "real", "1", "2", "2");
    [Fact] public void AnIntervalTwice() => Proved("the real roots of x^3 - 2 = 0 are exactly: one in (1, 2)", "x^3 - 2", "real", "(1, 2)", "(1, 4/2)");

    // ---- nobody can change a polynomial from outside

    [Fact] public void TheCoefficientsCannotBeChanged() => Assert.True(((IList<Rational>)new Polynomial(0, 3).Coefficients).IsReadOnly);

    [Fact] public void TheReasonNamesThePlace() => Declined("'pi' is not known here: a polynomial has the unknown x and fractions", "x - pi", "real");
}
