//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AngouriMath.Kernel.Json;
using AngouriMath.Kernel.Mcp;
using Xunit;

namespace AngouriMath.KernelTests;

/// <summary>The program amcheck, run as it is built, and its server with a kernel that is slow or broken on purpose.</summary>
public class ProgramTest
{
    private const string EToThePi = """{"left": "e^pi", "relation": ">", "right": "pi^e"}""";
    private const string EToThePiAnswer = """{"status":"proved","claim":"exp(pi) > exp(exp(1)*ln(pi))"}""";
    private const string Proved = """{"status":"proved",""";
    private const string False = """{"left": "1", "relation": ">", "right": "2"}""";
    private const string Unknown = """{"left": "sqrt(-1)", "relation": "=", "right": "1"}""";

    /// <summary>Only so that a fault here fails and does not hang.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    // ---- the command line

    private static Process Started(params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, "amcheck.dll"), .. arguments])
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = new UTF8Encoding(false)
        };
        return Process.Start(start)!;
    }

    private static (int Code, string Output, string Errors) Ran(string input, params string[] arguments)
    {
        using var program = Started(arguments);
        var errors = program.StandardError.ReadToEndAsync();
        var output = program.StandardOutput.ReadToEndAsync();
        program.StandardInput.Write(input);
        program.StandardInput.Close();
        Ends(program);
        return (program.ExitCode, output.Result, errors.Result);
    }

    private static void Ends(Process program)
    {
        if (program.WaitForExit(Patience)) return;
        program.Kill();
        Assert.True(false, "the program does not end");
    }

    [Theory]
    [InlineData(0, EToThePi)]
    [InlineData(1, False)]
    [InlineData(2, Unknown)]
    [InlineData(3, "{}")]
    public void OneRequest(int code, string request) => Assert.Equal((code, Claims.Check(request) + "\n", ""), Ran("", request));

    [Fact] public void ManyRequests()
    {
        var tooLong = new string(' ', LineReader.Longest) + "{}";
        var (code, output, errors) = Ran($"{EToThePi}\r\n\n  \n{False}\nnot JSON\n{tooLong}\n{EToThePi}");
        Assert.Equal([EToThePiAnswer, Claims.Check(False), Claims.Check("not JSON"), """{"status":"declined","reason":"the request is longer than 250000 characters"}""", EToThePiAnswer, ""], output.Split('\n'));
        Assert.Equal((3, ""), (code, errors));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n \n")]
    [InlineData("", "--unknown")]
    [InlineData("", EToThePi, EToThePi)]
    public void NothingIsAsked(string input, params string[] arguments)
    {
        var (code, output, errors) = Ran(input, arguments);
        Assert.Equal((4, ""), (code, output));
        Assert.Contains("amcheck", errors);
    }

    [Fact] public void Help()
    {
        var (code, output, _) = Ran("", "--help");
        Assert.Equal(0, code);
        var examples = output.Split('\'').Where(part => part.StartsWith('{')).ToList();
        Assert.Equal(14, examples.Count);
        foreach (var example in examples) Assert.StartsWith(Proved, Claims.Check(example));
    }

    [Fact] public void AnErrorInTheProgramIsNotAVerdict()
    {
        var (output, errors) = (new StringWriter(), new StringWriter());
        Assert.Equal(4, new CommandLine(output, errors, _ => throw new InvalidOperationException("broken")).Run(new LineReader(new StringReader("a\nb"))));
        var line = """{"status":"failed","reason":"an error in this program: nothing was found out about the claim"}""" + "\n";
        Assert.Equal(line + line, output.ToString());
        Assert.Contains("broken", errors.ToString());
    }

    /// <summary>With little room for calls inside of each other the kernel says "unknown", and a system that gives little must not change an answer.</summary>
    [Theory]
    [InlineData("exec dotnet \"$0\" \"$1\"", false)]
    [InlineData("echo \"$1\" | dotnet \"$0\"", false)]
    [InlineData("echo \"$2\" | dotnet \"$0\" mcp", true)]
    public void ASmallStack(string command, bool isServer)
    {
        if (OperatingSystem.IsWindows()) return;
        var deep = string.Concat(Enumerable.Range(1, 46).Select(k => $"1/(x + {k} + ")) + "1" + new string(')', 46);
        var request = $$"""{"antiderivative": "{{deep}}", "of": "1/7", "for_all": "x"}""";
        using var program = Process.Start(new ProcessStartInfo("sh", ["-c", "ulimit -s 1024; " + command, Path.Combine(AppContext.BaseDirectory, "amcheck.dll"), request, Call("1", request, "check_antiderivative")]) { RedirectStandardOutput = true })!;
        var output = program.StandardOutput.ReadToEndAsync();
        Ends(program);
        string? answer = null;
        var thread = new Thread(() => answer = Claims.Check(request), CommandLine.Stack);
        thread.Start();
        thread.Join();
        Assert.StartsWith("""{"status":"refuted",""", answer);
        Assert.Equal(answer, isServer ? Text(JsonNode.Parse(output.Result)!) : output.Result.TrimEnd('\n'));
    }

    // As a shell starts it. A server without input has nothing to do and ends well.
    [Theory]
    [InlineData(4, "", "<&-")]
    [InlineData(0, "mcp", "<&-")]
    [InlineData(4, "", "< /")]
    [InlineData(4, "mcp", "< /")]
    [InlineData(4, "'{}'", ">&-")]
    [InlineData(4, "'{}'", ">&- <&-")]
    [InlineData(3, "'{}'", "<&- 2>&-")]
    [InlineData(4, "", ">&- <&- 2>&-")]
    public void AClosedStream(int code, string arguments, string closed)
    {
        if (OperatingSystem.IsWindows()) return;
        using var program = Process.Start(new ProcessStartInfo("sh", ["-c", $"exec dotnet \"$0\" {arguments} {closed}", Path.Combine(AppContext.BaseDirectory, "amcheck.dll")]) { RedirectStandardError = true, RedirectStandardOutput = true })!;
        var errors = program.StandardError.ReadToEndAsync();
        Ends(program);
        Assert.Equal((code, code == 4 && !closed.Contains("2>")), (program.ExitCode, errors.Result.StartsWith("amcheck: ")));
    }

    /// <summary>A stream that takes nothing, and has nothing, each second time that it is asked.</summary>
    private sealed class Reluctant(int error) : MemoryStream
    {
        private bool willing = true;
        private void Ask() { willing = !willing; if (!willing) throw new IOException("", error); }
        public override int Read(byte[] buffer, int offset, int count) { Ask(); return base.Read(buffer, offset, Math.Min(count, 7)); }
        public override void Write(byte[] buffer, int offset, int count) { Ask(); Assert.InRange(count, 1, 512); base.Write(buffer, offset, count); }
    }

    [Theory]
    [InlineData(11)]
    [InlineData(35)]
    public void AStreamThatDoesNotWait(int error)
    {
        var text = string.Concat(Enumerable.Range(0, 500).Select(k => $"{k},"));
        var stream = new Reluctant(error);
        var patient = new PatientStream(stream);
        patient.Write(Encoding.ASCII.GetBytes(text));
        stream.Position = 0;
        Assert.Equal(text, new StreamReader(patient).ReadToEnd());
        Assert.Throws<IOException>(() => new PatientStream(new Reluctant(5)).Write([1], 0, 1));
    }

    // Under Windows the program writes to the stream of Console, which does not tell that a pipe is closed.
    [Theory]
    [InlineData]
    [InlineData("mcp")]
    public void NobodyReadsTheAnswers(params string[] arguments)
    {
        if (OperatingSystem.IsWindows()) return;
        using var program = Started(arguments);
        program.StandardOutput.Close();
        try
        {
            for (var watch = Stopwatch.StartNew(); !program.HasExited && watch.Elapsed < Patience;) program.StandardInput.Write("""{"jsonrpc":"2.0","id":1,"method":"ping"}""" + "\n");
        }
        catch (IOException) { }
        Ends(program);
        Assert.Equal((4, ""), (program.ExitCode, program.StandardError.ReadToEnd()));
    }

    // ---- a whole conversation with the program

    private const string SineAndCosine = """{"left": "sin(x)^2", "relation": "=", "right": "1 - cos(x)^2", "for_all": "x"}""";
    private const string SquareIsAtLeast2 = """{"left": "x^2", "relation": ">=", "right": "2", "solution": ["(-infinity, -sqrt(2)]", "[sqrt(2), infinity)"]}""";
    private const string QuadraticFormula = """{"polynomial": "a*x^2 + b*x + c", "over": "complex", "if": ["a != 0"], "roots": ["(-b + sqrt(b^2 - 4a*c))/(2a)", "(-b - sqrt(b^2 - 4a*c))/(2a)"]}""";
    private const string OfLn = """{"antiderivative": "x*ln(x) - x", "of": "ln(x)", "for_all": "x"}""";
    private const string IntegralOfLn = """{"integral_of": "ln(x)", "from": "1", "to": "e", "is": "1", "antiderivative": "x*ln(x) - x"}""";

    private const string Meta = """
        "_meta":{"io.modelcontextprotocol/protocolVersion":"2026-07-28","io.modelcontextprotocol/clientCapabilities":{}}
        """;

    /// <summary>The answers by id. Every line of the output has to be a message.</summary>
    private static Dictionary<string, JsonNode> Conversation(params string[] messages)
    {
        var (code, output, errors) = Ran(string.Concat(messages.Select(message => message + "\n")), "mcp");
        Assert.Equal((0, ""), (code, errors));
        var answers = output.Split('\n')[..^1].Select(line => JsonNode.Parse(line)!).ToList();
        Assert.All(answers, answer => Assert.Equal("2.0", (string?)answer["jsonrpc"]));
        return answers.ToDictionary(answer => answer["id"]?.ToJsonString() ?? "none");
    }

    private static string Asked(string id, string method, string parameters) => $$"""{"jsonrpc":"2.0","id":{{id}},"method":"{{method}}","params":{ {{parameters}} } }""";
    private static string Call(string id, string request, string tool = "check_comparison") => Asked(id, "tools/call", $$""" "name":"{{tool}}","arguments":{{request}} """);

    [Theory]
    [InlineData("2025-11-25", "2025-11-25")]
    [InlineData("2024-11-05", "2024-11-05")]
    [InlineData("2025-03-26", "2025-11-25")]
    [InlineData("2026-07-28", "2025-11-25")]              // it has no handshake
    public void WithAHandshake(string asked, string given)
    {
        var answers = Conversation(
            Asked("0", "initialize", $$""" "protocolVersion":"{{asked}}","capabilities":{},"clientInfo":{"name":"test","version":"1"} """),
            """{"jsonrpc":"2.0","method":"notifications/initialized"}""",
            """{"jsonrpc":"2.0","id":1,"method":"tools/list"}""",
            Call("2", EToThePi),
            Call("\"three\"", """{"polynomial": "x^3 - 2", "over": "real", "roots": ["(1, 2)"]}""", "check_roots"),
            Call("4", "{}"),
            """{"jsonrpc":"2.0","id":5,"method":"ping","params":{}}""",
            Call("6", SineAndCosine, "check_for_every_x"),
            Call("7", QuadraticFormula, "check_roots"),
            Call("8", OfLn, "check_antiderivative"),
            Call("9", IntegralOfLn, "check_integral"),
            Call("10", SquareIsAtLeast2, "check_solutions"));
        Assert.Equal(11, answers.Count);
        Assert.All(new[] { ("6", SineAndCosine), ("7", QuadraticFormula), ("8", OfLn), ("9", IntegralOfLn), ("10", SquareIsAtLeast2) }, call =>
        {
            Assert.StartsWith(Proved, Text(answers[call.Item1]));
            Assert.Equal((false, Claims.Check(call.Item2)), ((bool)answers[call.Item1]["result"]!["isError"]!, Text(answers[call.Item1])));
        });
        Assert.Equal(given, (string?)answers["0"]["result"]!["protocolVersion"]);
        Assert.Equal("angourimath-kernel", (string?)answers["0"]["result"]!["serverInfo"]!["name"]);
        Assert.Equal(["check_comparison", "check_for_every_x", "check_solutions", "check_roots", "check_antiderivative", "check_integral"], answers["1"]["result"]!["tools"]!.AsArray().Select(tool => (string?)tool!["name"]));
        var result = new JsonObject { ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = EToThePiAnswer }), ["isError"] = false };
        Assert.Equal(result.ToJsonString(), answers["2"]["result"]!.ToJsonString());
        Assert.Equal("""{"status":"proved","claim":"the real roots of x^3 - 2 = 0 are exactly: one in (1, 2)"}""", Text(answers["\"three\""]));
        Assert.Equal((true, Claims.Check("{}")), ((bool)answers["4"]["result"]!["isError"]!, Text(answers["4"])));
        Assert.Equal("{}", answers["5"]["result"]!.ToJsonString());
    }

    /// <summary>What <see cref="RunTogether"/> does is done for an argument, for a line and for an agent.</summary>
    [Fact] public void ArgumentsThatWereRunTogether()
    {
        const string request = """{"antiderivative": "x*ln(x) - x</antiderivative>\n<parameter name=\"of\">ln(x)", "for_all": ["x"]}""";
        var answer = RunTogether.Check(request, Claims.Check);
        Assert.StartsWith(Proved, answer);
        Assert.Equal((0, answer + "\n", ""), Ran("", request));
        Assert.Equal((0, answer + "\n", ""), Ran(request + "\n"));
        var served = Conversation(Call("1", request, "check_antiderivative"))["1"];
        Assert.Equal((false, answer), ((bool)served["result"]!["isError"]!, Text(served)));
    }

    /// <summary>All helps for language models are there, one after the other.</summary>
    [Fact] public void TheHelpsWorkTogether()
    {
        var (code, output, _) = Ran("""
            {"antiderivative": "t^2</antiderivative>\n<parameter name=\"of\">2t</parameter>\n<parameter name=\"for_all\">[\"t\"]"}
            {"antiderivative": "(t^2</antiderivative>\n<parameter name=\"of\">2t", "for_all": ["t"]}
            """);
        Assert.Equal(3, code);
        Assert.Equal("""
            {"status":"proved","claim":"for every real x for which F = x*x, its derivative F' by the rules and f = 2*x have a value: F' = f","note":"\"antiderivative\" held more than one argument. This was split off: \"of\": \"2t\", \"for_all\": [\"t\"]. Send each argument by itself. In this answer x stands for t"}
            {"status":"declined","reason":"\"antiderivative\" lacks a ')': the '(' at position 1 is not closed: '(x^2'","note":"\"antiderivative\" held more than one argument. This was split off: \"of\": \"2t\". Send each argument by itself. In this answer x stands for t"}

            """.ReplaceLineEndings("\n"), output);
    }

    /// <summary>What <see cref="RoundedRoots"/> adds is there too, also where the arguments were run together.</summary>
    [Fact] public void ARoundedRoot()
    {
        const string added = """If it is rounded, write an interval for it. This is proved: \"roots\": [\"(1.2598, 1.2600)\"]""";
        var (code, output, _) = Ran("""
            {"polynomial": "x^3 - 2", "over": "real", "roots": ["1.2599"]}
            {"polynomial": "x^3 - 2</polynomial><over>real", "roots": ["1.2599"]}
            """);
        Assert.Equal(1, code);
        Assert.All(output.Split('\n')[..^1], answer => Assert.Contains(added, answer));
        Assert.Equal((2, 1), (output.Split(added).Length - 1, output.Split("\"note\"").Length - 1));
    }

    private static readonly JsonSerializerOptions Relaxed = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static string? Text(JsonNode answer) => (string?)answer["result"]!["content"]![0]!["text"];

    [Fact] public void WithoutAHandshake()
    {
        var answers = Conversation(
            Asked("1", "server/discover", Meta),
            Asked("2", "tools/list", Meta),
            Asked("3", "tools/call", $$""" "name":"check_comparison","arguments":{{EToThePi}},{{Meta}} """),
            Asked("4", "tools/list", Meta.Replace("2026-07-28", "1900-01-01")),
            """{"jsonrpc":"2.0","id":5,"method":"tools/list","params":{"_meta":{"io.modelcontextprotocol/protocolVersion":"2026-07-28"}}}""",
            """{"jsonrpc":"2.0","id":6,"method":"server/discover"}""",
            Asked("7", "ping", Meta),
            Asked("8", "initialize", Meta),
            Asked("9", "tools/call", $$""" "name":"check_integral","arguments":{{IntegralOfLn}},{{Meta}} """),
            Asked("10", "tools/call", $$""" "name":"check_antiderivative","arguments":{{OfLn}},{{Meta}} """),
            Asked("11", "tools/call", $$""" "name":"check_for_every_x","arguments":{{SineAndCosine}},{{Meta}} """),
            Asked("12", "tools/call", $$""" "name":"check_roots","arguments":{{QuadraticFormula}},{{Meta}} """));
        foreach (var id in new[] { "1", "2", "3" })
            Assert.Equal(("complete", "angourimath-kernel"), ((string?)answers[id]["result"]!["resultType"], (string?)answers[id]["result"]!["_meta"]!["io.modelcontextprotocol/serverInfo"]!["name"]));
        foreach (var id in new[] { "1", "2" })
            Assert.Equal((3_600_000, "public"), ((int)answers[id]["result"]!["ttlMs"]!, (string?)answers[id]["result"]!["cacheScope"]));
        Assert.Equal("""["2026-07-28"]""", answers["1"]["result"]!["supportedVersions"]!.ToJsonString());
        Assert.Equal(EToThePiAnswer, Text(answers["3"]));
        Assert.Equal(new[] { IntegralOfLn, OfLn, SineAndCosine, QuadraticFormula }.Select(Claims.Check), new[] { "9", "10", "11", "12" }.Select(id => Text(answers[id])));
        Assert.Equal("""{"code":-32022,"message":"Unsupported protocol version","data":{"supported":["2026-07-28"],"requested":"1900-01-01"}}""", answers["4"]["error"]!.ToJsonString());
        Assert.Equal([-32602, -32602, -32601, -32601], new[] { "5", "6", "7", "8" }.Select(id => (int)answers[id]["error"]!["code"]!));
    }

    // ---- what a model reads about the tools is true

    private static JsonNode Tool(string name) => Tools.List().Single(tool => (string?)tool!["name"] == name)!;
    private static List<string> Members(JsonNode? json) => [.. json!.AsObject().Select(member => member.Key)];
    private static List<string> Texts(JsonNode? json) => [.. json!.AsArray().Select(text => (string)text!)];

    /// <summary>The answer to the example in each description, which says that it is proved.</summary>
    [Theory]
    [InlineData("check_comparison", "exp(pi) > exp(exp(1)*ln(pi))")]
    [InlineData("check_for_every_x", "for every real x with x > 0 for which both sides have a value: sqrt(x*x) = x")]
    [InlineData("check_solutions", "the real solutions of x^2 >= 2 are exactly the numbers in: (-infinity, 0 - sqrt(2)]; [0 + sqrt(2), infinity)")]
    [InlineData("check_roots", "the real roots of x^5 - 2*x^3 - 2*x^2 + 4 = 0 are exactly: 0 + sqrt(2); 0 - sqrt(2); one in (5/4, 13/10)")]
    [InlineData("check_antiderivative", "for every real x, a with a > 0 for which F = 2*arctan(x/a/(1 + sqrt(1 - x/a*(x/a)))), its derivative F' with respect to x by the rules and f = 1/sqrt(a*a - x*x) have a value: F' = f")]
    [InlineData("check_integral", "the integral of ln(x) from 1 to exp(1) is 1")]
    public void TheExampleOfATool(string name, string claim)
    {
        var (description, schema) = ((string)Tool(name)["description"]!, Tool(name)["inputSchema"]!);
        const string start = "This is proved: ";
        var example = description[(description.IndexOf(start) + start.Length)..description.IndexOf('\n')];
        Assert.Equal($$"""{"status":"proved","claim":"{{claim}}"}""", Claims.Check(example));
        // The example has all the names of the schema that have to be given, and the others are in the text once more.
        Assert.Empty(Texts(schema["required"]).Except(Members(JsonNode.Parse(example))));
        Assert.Empty(Members(JsonNode.Parse(example)).Except(Members(schema["properties"])));
        Assert.False((bool)schema["additionalProperties"]!);
    }

    /// <summary>The other example, of an integral that there is not.</summary>
    [Fact] public void TheExampleWithoutAnIntegral()
    {
        var description = (string)Tool("check_integral")["description"]!;
        var example = description[description.LastIndexOf('{')..(description.LastIndexOf('}') + 1)];
        Assert.StartsWith(" is proved.", description[(description.LastIndexOf('}') + 1)..]);
        Assert.StartsWith("""{"status":"proved","claim":"f = 1/x has no integral from 1 to infinity, """, Claims.Check(example));
    }

    [Fact] public void EachToolSaysWhatTheAnswerMeans()
    {
        Assert.Equal(Tools.Names, Tools.List().Select(tool => (string)tool!["name"]!));
        foreach (var tool in Tools.List())
            foreach (var part in new[] { "proved, refuted, unknown (this does NOT mean false) or declined (", "Read \"claim\": is it what you meant?" })
                Assert.Contains(part, (string)tool!["description"]!);
    }

    /// <summary>A model reads it in every conversation. These are 3,179 input tokens for Claude Haiku 5.5, measured with 5,776 characters.</summary>
    [Fact] public void TheToolsAreShort() => Assert.InRange(Tools.List().Sum(tool => $"{tool!["name"]}{tool["description"]}{tool["inputSchema"]!.ToJsonString(Relaxed)}".Length), 1, 6_700);

    /// <summary>The API of Claude refuses other names, and a client leaves out a tool that has one.</summary>
    [Fact] public void TheNamesInTheSchemasAreTakenByClients()
        => Assert.All(Tools.List().SelectMany(tool => Members(tool!["inputSchema"]!["properties"]).Append((string)tool["name"]!)), name => Assert.Matches("^[a-zA-Z0-9_-]{1,64}$", name));

    [Fact] public void WhatMayBeLeftOut()
        => Assert.Equal(["check_for_every_x: if", "check_roots: if", "check_antiderivative: if", "check_integral: antiderivative", "check_integral: pole"], Tools.List()
            .SelectMany(tool => Members(tool!["inputSchema"]!["properties"]).Except(Texts(tool["inputSchema"]!["required"])).Select(name => $"{tool["name"]}: {name}")));

    [Theory]
    [InlineData("""{"left": "2*10^(-3)", "relation": "=", "right": "0.002"}""")]
    [InlineData("""{"left": "ln(100)/ln(10)", "relation": "=", "right": "2"}""")]
    [InlineData("""{"left": "(sin(1) + cos(1))*tan(1)/sqrt(2) - pi", "relation": "!=", "right": "exp(1)^2"}""")]
    [InlineData("""{"polynomial": "x^2 - x - 1", "over": "real", "roots": ["(1 - sqrt(5))/2", "(1 + sqrt(5))/2"]}""")]
    [InlineData("""{"polynomial": "x^2 + 2/3", "over": "complex", "roots": ["i*sqrt(2/3)", "-sqrt(-2/3)"]}""")]
    [InlineData("""{"polynomial": "x^4 - 2x", "over": "real", "roots": ["0", "(1, 3/2)"]}""")]
    [InlineData("""{"polynomial": "x^2 + 1", "over": "real", "roots": []}""")]
    [InlineData("""{"polynomial": "a*x - b", "over": "complex", "if": ["a != 0"], "roots": ["b/a"]}""")]
    [InlineData("""{"polynomial": "(a - b)*x - 1", "over": "complex", "if": ["a != b"], "roots": ["1/(a - b)"]}""")]
    [InlineData("""{"polynomial": "a*x - b", "over": "real", "if": ["a != 0"], "roots": ["b/a"]}""")]
    [InlineData("""{"polynomial": "x^2 - a", "over": "real", "if": ["a > 0"], "roots": ["sqrt(a)", "-sqrt(a)"]}""")]
    [InlineData("""{"polynomial": "x^2 - b + c", "over": "real", "if": ["b <= c", "b != c"], "roots": []}""")]
    [InlineData("""{"left": "x/x", "relation": "=", "right": "1", "for_all": "x"}""")]
    [InlineData("""{"left": "sqrt(a^2)*x/x", "relation": "=", "right": "a + c", "for_all": ["x", "a", "c"], "if": ["a > 0", "x != 1", "c = 0"]}""")]
    [InlineData("""{"left": "x^4 + 1", "relation": ">", "right": "x", "for_all": ["x"]}""")]
    [InlineData("""{"left": "1/(x^2 + 1)", "relation": "<=", "right": "1", "for_all": ["x"]}""")]
    [InlineData("""{"left": "x^3", "relation": ">", "right": "2", "solution": ["((1, 2), infinity)"]}""")]
    [InlineData("""{"left": "x^2*(x - 3)^2/x", "relation": "=", "right": "0", "solution": ["3"]}""")]
    [InlineData("""{"left": "x^2 + 1", "relation": "<", "right": "0", "solution": []}""")]
    [InlineData("""{"antiderivative": "ln(x - a)/c", "of": "1/(x - a)", "for_all": ["x", "a", "c"], "if": ["a > 0", "x != 1", "c = 1"]}""")]
    [InlineData("""{"left": "tan(x) - (sqrt(abs(x)) + pi)/2.5", "relation": "=", "right": "sin(x)/cos(x) - (sqrt(abs(x)) + pi)*2/5", "for_all": "x"}""")]
    [InlineData("""{"left": "arcsin(x) + arctan(x)", "relation": "=", "right": "pi/2 - arccos(x) + arctan(x)", "for_all": "x"}""")]
    [InlineData("""{"left": "abs(1 - tan(1))/cot(2)", "relation": "<", "right": "sec(1) + csc(1) + sinh(1)*cosh(1)*tanh(1) + coth(1)*sech(1)*csch(1) + arcsinh(1) + arccosh(2) + arctanh(1/2)"}""")]
    [InlineData("""{"left": "a*(t + 1)", "relation": "=", "right": "t*a + a", "for_all": ["t", "a"]}""")]
    [InlineData("""{"antiderivative": "x/abs(x)*sinh(x)", "of": "x/abs(x)*cosh(x)", "for_all": ["x"]}""")]
    [InlineData("""{"antiderivative": "ln(x)", "of": "1/x", "for_all": "x"}""")]
    [InlineData("""{"antiderivative": "ln(abs(x))", "of": "1/x", "for_all": "x"}""")]
    [InlineData("""{"antiderivative": "e^x - exp(-x)", "of": "exp(x) + e^(-x)", "for_all": "x"}""")]
    [InlineData("""{"left": "(x + a)^2", "relation": "=", "right": "x^2 + 2a*x + a^2", "for_all": ["x", "a"]}""")]
    [InlineData("""{"antiderivative": "x^(n + 1)/(n + 1)", "of": "x^n", "for_all": ["x", "n"]}""")]
    [InlineData("""{"integral_of": "1/(1 + x^2)", "from": "0", "to": "sqrt(3)", "is": "pi/3", "antiderivative": "arctan(x)"}""")]
    [InlineData("""{"integral_of": "1/x", "from": "-1", "to": "1", "is": "none", "pole": "0"}""")]
    [InlineData("""{"integral_of": "tan(x)", "from": "0", "to": "2", "is": "none", "pole": "pi/2"}""")]
    public void WhatTheToolsSayCanBeWritten(string request) => Assert.StartsWith(Proved, Claims.Check(request));

    [Theory]
    [InlineData("refuted", """{"antiderivative": "ln(-x)", "of": "-1/x", "for_all": "x"}""")]
    [InlineData("unknown", """{"integral_of": "ln(x)", "from": "1", "to": "e", "is": "1"}""")]
    [InlineData("refuted", """{"integral_of": "1/x^2", "from": "-1", "to": "1", "is": "-2", "antiderivative": "-1/x"}""")]
    [InlineData("proved", """{"integral_of": "-1/(1 + x^2)", "from": "-1", "to": "1", "is": "-pi/2", "antiderivative": "arctan(1/x)"}""")]
    [InlineData("refuted", """{"integral_of": "-1/(1 + x^2)", "from": "-1", "to": "1", "is": "pi/2", "antiderivative": "arctan(1/x)"}""")]
    [InlineData("unknown", """{"integral_of": "1/sqrt(x)", "from": "0", "to": "1", "is": "none", "pole": "0"}""")]
    [InlineData("refuted", """{"integral_of": "1/x", "from": "-1", "to": "1", "is": "0", "pole": "0"}""")]
    [InlineData("refuted", """{"left": "x^3", "relation": ">", "right": "2", "solution": ["(1.26, infinity)"]}""")]
    [InlineData("declined", """{"left": "x + 1/x", "relation": ">=", "right": "2", "for_all": ["x"], "if": ["x > 0"]}""")]
    [InlineData("declined", """{"left": "a^2 + x^2", "relation": ">=", "right": "0", "for_all": ["x", "a"]}""")]
    [InlineData("declined", """{"left": "abs(x)", "relation": "<", "right": "2", "solution": ["(-2, 2)"]}""")]
    [InlineData("declined", """{"left": "log(100)", "relation": "=", "right": "2"}""")]
    [InlineData("declined", """{"left": "arccot(-1)", "relation": "<", "right": "0"}""")]
    [InlineData("declined", """{"left": "arcsec(2) + arccsc(2)", "relation": "=", "right": "pi/2"}""")]
    [InlineData("refuted", """{"integral_of": "1/x", "from": "-1", "to": "1", "is": "0", "antiderivative": "ln(abs(x))"}""")]
    [InlineData("proved", """{"integral_of": "1/(2 + cos(x))", "from": "0", "to": "2pi", "is": "2pi/sqrt(3)", "antiderivative": "2arctan(tan(x/2)/sqrt(3))/sqrt(3)"}""")]
    [InlineData("refuted", """{"integral_of": "1/(2 + cos(x))", "from": "0", "to": "2pi", "is": "0", "antiderivative": "2arctan(tan(x/2)/sqrt(3))/sqrt(3)"}""")]
    [InlineData("declined", """{"antiderivative": "x + C", "of": "1", "for_all": "x"}""")]
    [InlineData("declined", """{"antiderivative": "x", "of": "1"}""")]
    [InlineData("declined", """{"antiderivative": "sign(x)*x", "of": "sign(x)", "for_all": ["x"]}""")]
    [InlineData("declined", """{"antiderivative": "t", "of": "1", "for_all": ["t"]}""")]
    [InlineData("declined", """{"left": "x", "relation": "=", "right": "x"}""")]
    [InlineData("declined", """{"left": "a*x", "relation": "=", "right": "x*a", "for_all": "x"}""")]
    [InlineData("declined", """{"from": "1", "to": "e", "is": "1", "antiderivative": "x*ln(x) - x"}""")]
    [InlineData("proved", """{"integral_of": "e^(-x)", "from": "0", "to": "infinity", "is": "1", "antiderivative": "-e^(-x)"}""")]
    [InlineData("proved", """{"integral_of": "1/x^2", "from": "-infinity", "to": "-1", "is": "1", "antiderivative": "-1/x"}""")]
    [InlineData("proved", """{"integral_of": "1/x", "from": "1", "to": "infinity", "is": "none"}""")]
    [InlineData("refuted", """{"integral_of": "1/x", "from": "1", "to": "infinity", "is": "0", "antiderivative": "ln(x)"}""")]
    [InlineData("proved", """{"integral_of": "1/x", "from": "-1", "to": "1", "is": "none"}""")]
    [InlineData("unknown", """{"integral_of": "tan(x)", "from": "0", "to": "pi", "is": "none"}""")]
    [InlineData("proved", """{"integral_of": "tan(x)", "from": "0", "to": "pi", "is": "none", "pole": "pi/2"}""")]
    [InlineData("unknown", """{"integral_of": "2 + sin(x)", "from": "0", "to": "infinity", "is": "none"}""")]
    [InlineData("proved", """{"integral_of": "2 + sin(x)", "from": "0", "to": "infinity", "is": "none", "antiderivative": "2x - cos(x)"}""")]
    [InlineData("unknown", """{"integral_of": "sin(x)", "from": "0", "to": "infinity", "is": "none", "antiderivative": "-cos(x)"}""")]
    [InlineData("declined", """{"integral_of": "1/x", "from": "1", "to": "infinity", "is": "none", "pole": "infinity"}""")]
    [InlineData("proved", """{"integral_of": "1/x", "from": "0", "to": "infinity", "is": "none", "pole": "0"}""")]
    [InlineData("refuted", """{"polynomial": "x^2 - a", "over": "real", "roots": ["sqrt(a)", "-sqrt(a)"]}""")]
    [InlineData("declined", """{"polynomial": "x^3 - a", "over": "real", "if": ["a > 1", "a < 8"], "roots": ["(1, 2)"]}""")]
    [InlineData("declined", """{"polynomial": "x^2 - a", "over": "complex", "if": ["a > 0"], "roots": ["sqrt(a)", "-sqrt(a)"]}""")]
    public void WhatTheToolsWarnOf(string status, string request) => Assert.StartsWith($$"""{"status":"{{status}}",""", Claims.Check(request));

    [Fact] public void EveryChoiceInASchemaIsRead()
    {
        List<string> Choices(string tool, string of) => Texts(Tool(tool)["inputSchema"]!["properties"]![of]!["enum"]);
        Assert.Equal(["=", "!=", "<", ">", "<=", ">="], Choices("check_comparison", "relation"));
        Assert.Equal(["real", "complex"], Choices("check_roots", "over"));
        Assert.Equal(["=", "!=", "<", ">", "<=", ">="], Choices("check_for_every_x", "relation"));
        Assert.Equal(["=", "!=", "<", ">", "<=", ">="], Choices("check_solutions", "relation"));
        foreach (var relation in Choices("check_comparison", "relation"))
            foreach (var more in new[] { "", """, "for_all": ["x"]""", """, "solution": ["3"]""" })
                Assert.DoesNotContain("declined", Claims.Check($$"""{"left": "1", "relation": "{{relation}}", "right": "2"{{more}}}"""));
        foreach (var over in Choices("check_roots", "over")) Assert.DoesNotContain("declined", Claims.Check($$"""{"polynomial": "x", "over": "{{over}}", "roots": ["0"]}"""));
    }

    /// <summary>No request of a new kind is mended on its way, and a name too much or one that is there twice is declined.</summary>
    [Theory]
    [InlineData("""{"left": "x",  "relation": "=", "right": "x", "for_all": "x", "for_all": "x"}""")]
    [InlineData("""{"left": "x", "relation": "=", "right": "x", "for\u0020all": "x", "for_all": "x"}""")]
    [InlineData("""{"antiderivative": "x", "of": "2", "of": "1", "for_all": "x"}""")]
    [InlineData("""{"antiderivative": "x", "of": "1", "for ALL": "x"}""")]
    [InlineData("""{"integral_of": "2", "integral_of": "1", "from": "0", "to": "1", "is": "1", "antiderivative": "x"}""")]
    [InlineData("""{"integral_of": "1", "from": "0", "to": "1", "is": "1", "antiderivative": "x", "for_all": "x"}""")]
    [InlineData("""{"polynomial": "a*x", "over": "complex", "if": ["a != 0"], "if": [], "roots": ["0"]}""")]
    public void AWrongNameOfANewKindIsDeclined(string request)
    {
        foreach (var tool in Tools.Names)
        {
            string? seen = null;
            var answer = JsonNode.Parse(Served(Call("1", request, tool), text => { seen = text; return Claims.Check(text); }))!;
            Assert.Equal(request, seen);
            Assert.StartsWith("""{"status":"declined",""", Text(answer));
            Assert.True((bool)answer["result"]!["isError"]!);
        }
    }

    // ---- the server and messages that make no sense: each line, and the code of the error, with the id where it can be read

    private static string Served(string messages, Func<string, string> check)
    {
        var output = new StringWriter();
        Assert.Equal(0, Task.Run(new Server(new LineReader(new StringReader(messages)), output, new StringWriter(), check).Run).WaitAsync(Patience).GetAwaiter().GetResult());
        return output.ToString();
    }

    [Theory]
    [InlineData("not JSON", null, -32700)]
    [InlineData("\0", null, -32700)]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"ping"}{}""", null, -32700)]
    [InlineData("1", null, -32600)]
    [InlineData("""[{"jsonrpc":"2.0","id":1,"method":"ping"}]""", null, -32600)]
    [InlineData("{}", null, -32600)]
    [InlineData("""{"jsonrpc":"2.0","id":null,"method":"ping"}""", null, -32600)]
    [InlineData("""{"jsonrpc":"2.0","id":{},"method":"ping"}""", null, -32600)]
    [InlineData("""{"jsonrpc":"2.0","id":1,"id":2,"method":"ping"}""", null, -32600)]
    [InlineData("""{"jsonrpc":"2.0","id":"\ud800","method":"ping"}""", null, -32600)]
    [InlineData("""{"jsonrpc":"2.0","id":1.5,"method":"ping"}""", null, -32600)]
    [InlineData("""{"jsonrpc":"2.0","id":7.0,"method":"ping"}""", null, -32600)]
    [InlineData("""{"jsonrpc":"2.0","id":1}""", "1", -32600)]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":2}""", "1", -32600)]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"\ud800"}""", "1", -32600)]
    [InlineData("""{"jsonrpc":"2.0","id":"a\"b","method":"nothing"}""", "\"a\\\"b\"", -32601)]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"tools/call"}""", "1", -32602)]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":[]}""", "1", -32602)]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":7}}""", "1", -32602)]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"check"}}""", "1", -32602)]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"check_roots","arguments":[]}}""", "1", -32602)]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"check_roots","arguments":{},"arguments":{}}}""", "1", -32600)]
    public void NoSense(string message, string? id, int code)
    {
        // The server goes on after it.
        var answers = Served(message + "\n" + """{"jsonrpc":"2.0","id":"next","method":"ping"}""", _ => throw new InvalidOperationException()).Split('\n');
        Assert.Equal(3, answers.Length);
        var answer = JsonNode.Parse(answers[0])!;
        Assert.Equal((id, code), (answer["id"]?.ToJsonString(Relaxed), (int)answer["error"]!["code"]!));
        Assert.Equal("""{"jsonrpc":"2.0","id":"next","result":{}}""", answers[1]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \r")]
    [InlineData("""{"jsonrpc":"2.0","method":"nothing"}""")]
    [InlineData("""{"jsonrpc":"2.0","method":"\ud800"}""")]
    [InlineData("""{"jsonrpc":"2.0","method":"ping","method":"ping"}""")]
    [InlineData("""{"jsonrpc":"2.0","method":"notifications/cancelled"}""")]
    [InlineData("""{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":99}}""")]
    [InlineData("""{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId\ud800":99}}""")]
    [InlineData("""{"jsonrpc":"2.0","id":1,"result":{}}""")]
    public void NotAnswered(string message) => Assert.Equal("", Served(message, _ => throw new InvalidOperationException()));

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    public void TheLongestLine(string end)
    {
        var longest = new string('x', LineReader.Longest);
        Assert.True(new LineReader(new StringReader(longest + end)).Next(out var text));
        Assert.Equal(longest, text);
        Assert.True(new LineReader(new StringReader(longest + "x" + end)).Next(out text));
        Assert.Null(text);
    }

    [Fact] public void ALineThatIsTooLong()
    {
        var answers = Served(new string('x', 3 * LineReader.Longest) + "\n" + """{"jsonrpc":"2.0","id":1,"method":"ping"}""", Claims.Check).Split('\n');
        Assert.Equal(["""{"jsonrpc":"2.0","error":{"code":-32600,"message":"a message is longer than 250000 characters"}}""", """{"jsonrpc":"2.0","id":1,"result":{}}""", ""], answers);
    }

    /// <summary>A library that reads the arguments keeps the last of two equal names, and "2 = 2" would be proved.</summary>
    [Fact] public void TheRequestReachesTheKernelAsItIs()
    {
        const string request = """{"left": "1", "left":  "2", "relation": "=", "right": "\u0032"}""";
        var seen = new ConcurrentQueue<string>();
        var answer = JsonNode.Parse(Served(Call("1", request), text => { seen.Enqueue(text); return Claims.Check(text); }))!;
        Assert.Equal([request], seen);
        Assert.Equal("""{"status":"declined","reason":"the request is not valid JSON, or has a name twice"}""", Text(answer));
    }

    [Theory]
    [InlineData("""{"status":"proved","claim":"a \"b\" \\ \n + é 𝔸 <&>"}""")]
    [InlineData("""  { "status" : "unknown" }  """)]
    public void TheAnswerIsPassedOnAsItIs(string answer) => Assert.Equal(answer, Text(JsonNode.Parse(Served(Call("1", "{}"), _ => answer))!));

    [Theory]
    [InlineData("")]
    [InlineData("no JSON")]
    [InlineData("{}")]
    [InlineData(null)]
    public void AnErrorInTheKernelIsNotAVerdict(string? answer)
    {
        var message = JsonNode.Parse(Served(Call("1", "{}"), _ => answer ?? throw new InvalidOperationException("broken")))!;
        Assert.Equal((1, -32603), ((int)message["id"]!, (int)message["error"]!["code"]!));
    }

    // ---- several requests at once, with a kernel that waits until it is told to go on

    private sealed class Talk : IDisposable
    {
        private readonly AnonymousPipeServerStream toServer = new(PipeDirection.Out), fromServer = new(PipeDirection.In);
        private readonly ConcurrentDictionary<string, TaskCompletionSource> gates = new();
        private readonly StreamWriter input;
        private readonly StreamReader output;
        private readonly Task<int> server;
        private volatile bool over;
        public readonly BlockingCollection<string> Started = [];

        public Talk()
        {
            var read = new StreamReader(new AnonymousPipeClientStream(PipeDirection.In, toServer.ClientSafePipeHandle));
            var write = new StreamWriter(new AnonymousPipeClientStream(PipeDirection.Out, fromServer.ClientSafePipeHandle));
            (input, output) = (new(toServer) { AutoFlush = true }, new(fromServer));
            server = Task.Factory.StartNew(() => { var code = new Server(new LineReader(read), write, TextWriter.Null, Check).Run(); write.Dispose(); return code; }, TaskCreationOptions.LongRunning);
        }

        private TaskCompletionSource Gate(string name) => gates.GetOrAdd(name, _ => new(TaskCreationOptions.RunContinuationsAsynchronously));

        private string Check(string request)
        {
            Started.Add(request);
            var gate = Gate(request);
            if (!over) gate.Task.Wait();
            return $$"""{"status":"proved","claim":{{request}}}""";
        }

        public void Say(string message) => input.WriteLine(message);
        public void Ask(int id, int request) => Say(Call($"{id}", Request(request)));
        public void Cancel(int id) => Say($$"""{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":{{id}} } }""");
        public void Finish(int request) => Gate(Request(request)).SetResult();
        public static string Request(int request) => $$"""{"request":{{request}}}""";
        public void Starts(int request) => Assert.Equal(Request(request), Started.TryTake(out var started, Patience) ? started : "nothing");

        public void Hears(int id, int request)
        {
            var message = JsonNode.Parse(Next()!)!;
            Assert.Equal((id, $$"""{"status":"proved","claim":{{Request(request)}}}"""), ((int)message["id"]!, Text(message)));
        }
        public void HearsPing() => Assert.Equal("""{"jsonrpc":"2.0","id":0,"result":{}}""", Ping());
        public string? Ping() { Say("""{"jsonrpc":"2.0","id":0,"method":"ping"}"""); return Next(); }
        public void HearsNothingMore() { input.Close(); Assert.Null(Next()); Assert.Equal(0, server.Result); }
        public string? Next() => Task.Run(output.ReadLine).WaitAsync(Patience).GetAwaiter().GetResult();

        // Where a test has failed, a request may still wait, and the pipe would wait for it.
        public void Dispose()
        {
            over = true;
            foreach (var gate in gates.Values) gate.TrySetResult();
            input.Dispose();
            output.Dispose();
        }
    }

    [Fact] public void ASlowRequestDoesNotHoldUpTheOthers()
    {
        using var talk = new Talk();
        talk.Ask(1, 1); talk.Starts(1);
        talk.HearsPing();
        talk.Ask(2, 2); talk.Starts(2);
        talk.Finish(2); talk.Hears(2, 2);
        talk.Finish(1); talk.Hears(1, 1);
        talk.HearsNothingMore();
    }

    [Fact] public void ACancelledRequestIsNotAnswered()
    {
        using var talk = new Talk();
        talk.Ask(1, 1); talk.Starts(1);
        talk.Cancel(1);
        talk.HearsPing();       // the cancellation has been read
        talk.Finish(1);
        talk.HearsNothingMore();
    }

    [Fact] public void ACancelledRequestThatWaitsIsNotStarted()
    {
        using var talk = new Talk();
        for (var k = 1; k <= 4; k++) { talk.Ask(k, k); talk.Starts(k); }
        talk.Ask(5, 5); talk.Ask(6, 6);
        talk.Cancel(5);
        talk.HearsPing();
        talk.Finish(1); talk.Hears(1, 1);
        talk.Starts(6);
        for (var k = 2; k <= 4; k++) { talk.Finish(k); talk.Hears(k, k); }
        talk.Finish(6); talk.Hears(6, 6);
        talk.HearsNothingMore();
        Assert.Empty(talk.Started);
    }

    /// <summary>The verdict on the first claim must not come back as the verdict on the second.</summary>
    [Fact] public void AnIdThatIsUsedAgainAfterACancellation()
    {
        using var talk = new Talk();
        talk.Ask(1, 1); talk.Starts(1);
        talk.Cancel(1);
        talk.Ask(1, 2); talk.Starts(2);
        talk.Finish(1);
        talk.Ask(3, 3); talk.Starts(3); talk.Finish(3); talk.Hears(3, 3);
        talk.Finish(2); talk.Hears(1, 2);
        talk.HearsNothingMore();
    }

    /// <summary>The same id written in two ways.</summary>
    [Fact] public void AnIdIsWhatItMeans()
    {
        using var talk = new Talk();
        talk.Say(Call("\"a/b\"", Talk.Request(1))); talk.Starts(1);
        talk.Say(Call("\"a\\/\\u0062\"", Talk.Request(2)));
        Assert.Contains("another request with this id is not answered yet", talk.Next());
        talk.Say("""{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":"\u0061\/b"}}""");
        talk.HearsPing();
        talk.Finish(1);
        talk.HearsNothingMore();
    }

    [Fact] public void ManyThatWaitDoNotHoldUpAPing()
    {
        using var talk = new Talk();
        for (var k = 1; k <= 4; k++) { talk.Ask(k, k); talk.Starts(k); }
        for (var k = 5; k <= 300; k++) talk.Ask(k, k);
        talk.HearsPing();
        for (var k = 5; k <= 300; k++) talk.Cancel(k);
        talk.HearsPing();
        for (var k = 1; k <= 4; k++) { talk.Finish(k); talk.Hears(k, k); }
        talk.HearsNothingMore();
        Assert.Empty(talk.Started);
    }

    [Fact] public void MoreThanCanWait()
    {
        using var talk = new Talk();
        for (var k = 1; k <= 4; k++) { talk.Ask(k, k); talk.Starts(k); }
        var large = $$"""{"text":"{{new string('a', 200_000)}}"}""";
        for (var k = 5; k <= 103; k++) talk.Say(Call($"{k}", large));
        talk.HearsPing();
        talk.Say(Call("104", large));
        Assert.Contains("too many requests are waiting", talk.Next());
        for (var k = 5; k <= 103; k++) talk.Cancel(k);
        talk.HearsPing();       // the cancellations have been read
        talk.Finish(1); talk.Hears(1, 1);
        talk.Ask(104, 104); talk.Starts(104);       // there is room again, and the id is free
        talk.Finish(104); talk.Hears(104, 104);
        for (var k = 2; k <= 4; k++) { talk.Finish(k); talk.Hears(k, k); }
        talk.HearsNothingMore();
    }

    [Fact] public void AnIdThatIsInUse()
    {
        using var talk = new Talk();
        talk.Ask(1, 1); talk.Starts(1);
        talk.Ask(1, 2);
        Assert.Contains("another request with this id is not answered yet", talk.Next());
        talk.Finish(1); talk.Hears(1, 1);
        talk.HearsNothingMore();
    }

    [Fact] public void MoreRequestsThanCanWait()
    {
        var calls = string.Join('\n', Enumerable.Range(0, 500).Select(k => Call($"{k}", $$"""{"left": "{{k}} + pi", "relation": "=", "right": "pi + {{k}}"}""")));
        var answers = Served(calls, Claims.Check).Split('\n')[..^1].Select(line => JsonNode.Parse(line)!).ToDictionary(answer => (int)answer["id"]!);
        Assert.Equal(500, answers.Count);
        for (var k = 0; k < 500; k++) Assert.Equal($$"""{"status":"proved","claim":"{{k}} + pi = pi + {{k}}"}""", Text(answers[k]));
    }
}
