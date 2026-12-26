//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using AngouriMath.Kernel;
using AngouriMath.Kernel.Json;
using Xunit;

namespace AngouriMath.KernelTests;

public class ComparisonTest
{
    private static JsonNode Check(string left, string relation, string right)
        => JsonNode.Parse(Claims.Check(new JsonObject { ["left"] = left, ["relation"] = relation, ["right"] = right }.ToJsonString()))!;

    private static void Is(string status, string left, string relation, string right) => Assert.Equal(status, (string?)Check(left, relation, right)["status"]);
    private static void Declined(string reason, string left) { var answer = Check(left, "=", "1"); Assert.Equal(("declined", reason), ((string?)answer["status"], (string?)answer["reason"])); }

    [Theory]
    [InlineData("e^pi", ">", "pi^e", "exp(pi) > exp(exp(1)*ln(pi))")]
    [InlineData("sqrt(2) + sqrt(3)", "=", "sqrt(5 + 2sqrt(6))", "sqrt(2) + sqrt(3) = sqrt(5 + 2*sqrt(6))")]
    [InlineData("1/sqrt(2)", "=", "sqrt(2)/2", "1/sqrt(2) = sqrt(2)/2")]
    [InlineData("0.1 + 0.2", "=", "0.3", "3/10 = 3/10")]
    [InlineData("0.999999", "!=", "1", "999999/1000000 != 1")]
    [InlineData("1", "!=", "0.999999", "1 != 999999/1000000")]
    [InlineData("355/113", ">=", "pi", "355/113 >= pi")]
    [InlineData("sqrt(4)", ">=", "2", "sqrt(4) >= 2")]
    [InlineData("sqrt(4)", "<=", "2", "sqrt(4) <= 2")]
    [InlineData("2pi - (pi + 1)", ">", "2", "2*pi - (pi + 1) > 2")]
    [InlineData("(sqrt(2) + 1)*pi/(2pi)", ">", "1", "(sqrt(2) + 1)*pi/(2*pi) > 1")]
    [InlineData("pi*(1/3)*(2pi)", ">", "6", "pi*(1/3)*(2*pi) > 6")]
    [InlineData("sin(3)", "<=", "1", "sin(3) <= 1")]
    [InlineData("tan(1)", ">", "1.55", "sin(1)/cos(1) > 31/20")]
    [InlineData("2^(1/2)", "=", "sqrt(2)", "sqrt(2) = sqrt(2)")]
    [InlineData("-(2 - sqrt(3)) - 5", "<", "-5", "-(2 - sqrt(3)) - 5 < -5")]
    public void Proved(string left, string relation, string right, string claim)
    {
        var answer = Check(left, relation, right);
        Assert.Equal(("proved", claim, null), ((string?)answer["status"], (string?)answer["claim"], (string?)answer["reason"]));
    }

    [Theory]
    [InlineData("sqrt(2)", "=", "1.41421356", "the left side is larger")]
    [InlineData("sqrt(2)", "=", "1.41421357", "the right side is larger")]
    [InlineData("sqrt(2)", "<", "1.4", "the left side is larger")]
    [InlineData("pi", ">", "22/7", "the right side is larger")]
    [InlineData("sqrt(8)", "!=", "2sqrt(2)", "the two sides are equal")]
    [InlineData("sqrt(8)", "<", "2sqrt(2)", "the two sides are equal")]
    [InlineData("sqrt(8)", ">", "2sqrt(2)", "the two sides are equal")]
    [InlineData("e", "<=", "2.7", "the left side is larger")]
    [InlineData("e", ">=", "2.8", "the right side is larger")]
    public void Refuted(string left, string relation, string right, string reason)
    {
        var answer = Check(left, relation, right);
        Assert.Equal(("refuted", reason), ((string?)answer["status"], (string?)answer["reason"]));
    }

    // Equal, but nothing here proves it.
    [Theory, InlineData("cos(pi/7) - cos(2pi/7) + cos(3pi/7)", "1/2")]
    public void Unknown(string left, string right) { foreach (var relation in new[] { "=", "!=", "<", ">", "<=", ">=" }) Is("unknown", left, relation, right); }

    // A side without a value is in no relation to anything, also not where the part without a value seems to cancel.
    [Theory]
    [InlineData("ln(0)")] [InlineData("sqrt(-1)")] [InlineData("(-8)^(1/3)")] [InlineData("(-1)^(1/2)")] [InlineData("0*ln(0)")] [InlineData("ln(0)^0")]
    [InlineData("1/(sqrt(2)^2 - 2)")] [InlineData("(sqrt(2)^2 - 2)^0")] [InlineData("ln(-1) - ln(-1)")] [InlineData("sqrt(-1)*sqrt(-1)")] [InlineData("0/ln(0)")] [InlineData("0^(1/3)")] [InlineData("0^pi")]
    public void NoValue(string left) { foreach (var relation in new[] { "=", "!=", "<", ">", "<=", ">=" }) foreach (var right in new[] { "0", "1", "-1", left }) Is("unknown", left, relation, right); }

    [Theory]
    [InlineData("log(100)", "'log' is not read, as its base differs between books: write ln(x), or ln(x)/ln(10)")]
    [InlineData("i", "'i' is not known here: these are claims about real numbers")]
    [InlineData("x + 1", "'x' is not known here, as this has to be a number. An equation for every x also has \"for_all\": \"x\"")]
    [InlineData("0^0", "0^0 has no value")]
    [InlineData("1/0", "a division by 0")]
    [InlineData("0^(-1)", "a division by 0")]
    [InlineData("2^3^2", "a power of a power needs brackets")]
    [InlineData("2^pi^2", "a power of a power needs brackets")]
    [InlineData("2^(3)^2", "a power of a power needs brackets")]
    [InlineData("sin 1", "'sin' is not known here: a number is written with fractions, pi, e, abs, sqrt, exp, ln, sin, cos, tan, cot, sec, csc, arcsin, arccos, arctan, sinh, cosh, tanh, coth, sech, csch, arcsinh, arccosh and arctanh")]
    [InlineData("1e-3", "'1e' followed by a power is not read: write 5*10^(-3) for 5e-3, and 5*e - 3 for e = 2.718...")]
    [InlineData("sqrt(6.02E+23)", "'6.02E' followed by a power is not read: write 5*10^(-3) for 5e-3, and 5*e - 3 for e = 2.718...")]
    [InlineData("1e3", "'1e' followed by a power is not read: write 5*10^(-3) for 5e-3, and 5*e - 3 for e = 2.718...")]
    [InlineData("0.3(3)", "a multiplication sign is missing after a decimal")]
    [InlineData("1/2pi", "a multiplication sign is missing after a division")]
    public void NotRead(string left, string reason) => Declined(reason, left);

    [Fact] public void Powers() { Is("proved", "e^2", "<", "7.4"); Is("proved", "e^(-2)", "<", "0.136"); Is("proved", "e^sqrt(2)", ">", "4.11"); Is("proved", "(e^2)^3", ">", "403"); Is("proved", "2^1.5", "=", "sqrt(8)"); Is("proved", "2^(-3/2)", "=", "sqrt(2)/4"); Is("unknown", "(-1)^(3/2)", "<", "1"); }
    [Fact] public void EBesideANumber() { Is("proved", "2e - 3", ">", "2.4"); Is("proved", "2e", ">", "5.4"); Is("proved", "2e^(-3)", "<", "0.1"); Is("proved", "2*e-3", ">", "2.4"); }
    [Fact] public void ALongSum() => Declined("the number is nested too deeply, or has more than 200 parts in a row", string.Join("+", Enumerable.Repeat("pi", 201)));
    // Each of these took ten seconds to minutes, as huge numbers or as one part that was worked out hundreds of times.
    [Fact] public void ShortTextsWithMuchWork()
    {
        foreach (var text in new[] { "(pi*e^16000.5)^100", "sqrt((pi*e^(-16000.5))^100)", string.Join("+", Enumerable.Repeat("ln(9)", 190)), string.Join("+", Enumerable.Repeat("ln(ln(9))", 190)) })
        {
            var time = System.Diagnostics.Stopwatch.StartNew();
            Assert.Contains((string?)Check(text, "=", text)["status"], new[] { "unknown", "proved" });
            // With this, algebra does not end it early.
            Assert.Contains((string?)Check(text, "=", text + "+ sqrt(4*pi) - 2sqrt(pi)")["status"], new[] { "unknown", "proved" });
            Assert.True(time.Elapsed < TimeSpan.FromSeconds(20), $"{text}: {time.Elapsed}");
        }
    }
    // tan(x) is sin(x)/cos(x), so forty of them in each other hold x 2^40 times.
    [Fact] public void TanManyTimesInItself() => Declined("a number gets too long", string.Concat(Enumerable.Repeat("tan(", 40)) + "1/9" + new string(')', 40));
    [Fact] public void TheReasonOfUnknownNamesTheLimitsToo()
        => Assert.Equal("neither the claim nor its opposite is proved: the sides may be equal or too close to tell, one may have no value, or a number is beyond the limits", (string?)Check("sin(10^100)", "<", "2")["reason"]);
    [Fact] public void OnASmallStack()
    {
        var text = string.Join("+", Enumerable.Repeat("pi", 199));
        string? status = null;
        var thread = new Thread(() => status = (string?)Check(text, ">", "1")["status"], 512 * 1024);
        thread.Start();
        thread.Join();
        Assert.True(status is "proved" or "unknown", status);
    }
    // The text of the claim takes more of the stack than all else.
    [Theory]
    [InlineData("+")]
    [InlineData("-")]
    [InlineData("*")]
    [InlineData("/")]
    public void OnAStackThatIsTooSmall(string sign)
    {
        var (text, answer) = (string.Join(sign, Enumerable.Repeat("pi", 190)), (JsonNode?)null);
        var thread = new Thread(() => UseUp(), 256 * 1024);
        thread.Start();
        thread.Join();
        Assert.Equal("declined", (string?)answer!["status"]);
        Assert.Equal("the stack is too small for a number that is nested this deeply", (string?)answer["reason"]);

        // A new thread can get the stack of one that has ended, and that can be larger than what is asked for. So all of it is used up, until only 32 KB more are left than .NET calls sufficient.
        int UseUp()
        {
            Span<byte> used = stackalloc byte[4096];
            used.Fill(1);
            var above = RuntimeHelpers.TryEnsureSufficientExecutionStack() ? UseUp() + used[^1] : 0;
            if (above == 8) answer = Check(text, "=", "1");
            return above;
        }
    }
    [Fact] public void TheTextOfATermThatIsNestedTooDeeply()
        => Assert.Throws<InsufficientExecutionStackException>(() => Enumerable.Repeat(Term.Pi, 100_000).Aggregate((a, b) => a + b).ToString());
    [Fact] public void ManyFunctions() => Declined("checking this would take too long: it has more than 50 different functions and roots", string.Join("+", Enumerable.Range(2, 51).Select(n => $"ln({n})")));
    [Fact] public void OtherRequests()
    {
        Assert.Contains("\\\"relation\\\" has to be", Claims.Check("""{"left": "1", "relation": "==", "right": "1"}"""));
        Assert.Contains("left has to be a text", Claims.Check("""{"relation": "=", "right": "1"}"""));
        Assert.Contains("'roots' is not known", Claims.Check("""{"left": "1", "relation": "=", "right": "1", "roots": []}"""));
        Assert.Contains("'left' is not known", Claims.Check("""{"left": "1", "right": "1"}"""));
    }
}
