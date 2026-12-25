//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Concurrent;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AngouriMath.Kernel.Mcp;

/// <summary>A server of the Model Context Protocol: one JSON-RPC message on each line of a stream, and nothing else on it.</summary>
/// <remarks>
/// Two forms of the protocol are spoken. Since 2026-07-28 each request names its version in "_meta" and there is no handshake. Before that a
/// client begins with "initialize". https://modelcontextprotocol.io/specification/2026-07-28/basic/versioning
/// This is written by hand, as the arguments have to reach the kernel as the text they came in: a library that reads them first keeps one
/// of two equal names, and so turns a request that the kernel declines into a claim that nobody made.
/// </remarks>
internal sealed class Server(LineReader input, TextWriter output, TextWriter errors, Func<string, string> check)
{
    private const string Version = "2026-07-28";
    // 2025-03-26 is left out: it asks a server to take several messages in one array.
    private static readonly string[] VersionsWithHandshake = ["2025-11-25", "2025-06-18", "2024-11-05"];

    private const string Protocol = "io.modelcontextprotocol/";
    private static JsonObject Name => new() { ["name"] = "angourimath-kernel", ["version"] = typeof(Server).Assembly.GetName().Version!.ToString(3) };

    // A claim can take seconds, so other requests go on meanwhile. Those that wait may have this many characters together. A further one is
    // refused, and does not wait for room, as then a ping or a cancellation behind it would wait too.
    private const int Workers = 4, MostWaiting = 20_000_000;
    private readonly BlockingCollection<Call> waiting = [];
    private long charactersWaiting;
    private readonly ConcurrentDictionary<string, Call> open = new();
    private readonly TaskCompletionSource<int> ended = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>A class and not a record: if a client cancels a call and uses its id again, the two calls are not the same.</summary>
    /// <remarks>
    /// The protocol forbids to use an id again, and this cannot make it safe: the first answer may be under way when the cancellation comes.
    /// Then only the "claim" in the answer tells which one it is.
    /// </remarks>
    private sealed class Call(string id, string request, bool modern)
    {
        public string Id => id;
        public string Request => request;
        public bool Modern => modern;
    }

    private sealed class RefusedException(int code, string message, JsonNode? data = null) : Exception(message)
    {
        public int Code => code;
        public JsonNode? Details => data;
    }

    private const int NotJson = -32700, NotARequest = -32600, UnknownMethod = -32601, WrongParameters = -32602, InternalError = -32603, TooManyWait = -32000, UnknownVersion = -32022;

    /// <summary>Serves until the input ends and all is answered, or until nobody reads the answers. Returns the exit code.</summary>
    public int Run()
    {
        // The threads are in the background, so that none that waits for input keeps the program alive.
        var workers = Enumerable.Range(0, Workers).Select(_ => new Thread(Work, CommandLine.Stack) { IsBackground = true }).ToList();
        workers.ForEach(worker => worker.Start());
        new Thread(() =>
        {
            var code = 0;
            try
            {
                while (input.Next(out var line))
                    if (line is null) Send(Refusal(null, new(NotARequest, $"a message is longer than {LineReader.Longest} characters")));
                    else if (!string.IsNullOrWhiteSpace(line)) Receive(line);
            }
            catch (IOException e)
            {
                errors.WriteLine($"amcheck: the input cannot be read: {e.Message}");
                code = CommandLine.NoAnswer;
            }
            waiting.CompleteAdding();
            workers.ForEach(worker => worker.Join());
            ended.TrySetResult(code);
        }) { IsBackground = true }.Start();
        return ended.Task.Result;
    }

    private void Work()
    {
        foreach (var call in waiting.GetConsumingEnumerable())
        {
            Interlocked.Add(ref charactersWaiting, -call.Request.Length);
            if (!IsOpen(call)) continue;
            JsonObject message;
            try { message = Message(call.Id, "result", Result(Answer(check(call.Request)), call.Modern)); }
            catch (Exception e)
            {
                errors.WriteLine(e);
                message = Refusal(call.Id, new(InternalError, "an error in this program: nothing was found out about the claim"));
            }
            // A call that was cancelled is not answered.
            if (open.TryRemove(KeyValuePair.Create(call.Id, call))) Send(message);
        }
    }

    /// <summary>The answer of the kernel, as it is. That a request is declined is an error of the caller, who can mend it.</summary>
    private static JsonObject Answer(string answer) => new()
    {
        ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = answer }),
        ["isError"] = CommandLine.Status(answer) == "declined"
    };

    private bool IsOpen(Call call) => open.TryGetValue(call.Id, out var found) && found == call;

    private void Receive(string line)
    {
        string? id = null;
        try
        {
            using var json = Parsed(line);
            var message = json.RootElement;
            if (message.ValueKind != JsonValueKind.Object) throw new RefusedException(NotARequest, "a message has to be one JSON object");
            if (Member(message, "id") is not { } given)
            {
                if (!message.TryGetProperty("method", out _)) throw new RefusedException(NotARequest, "a message has to have a \"method\"");
                Notice(message);
                return;
            }
            id = Id(given) ?? throw new RefusedException(NotARequest, "an id has to be a text or a whole number of at most 18 digits");
            var method = Member(message, "method");
            if (method is null && (Member(message, "result") ?? Member(message, "error")) is not null) return;     // an answer, though nothing was asked
            if (method is not { ValueKind: JsonValueKind.String }) throw new RefusedException(NotARequest, "a request has to have a \"method\", which is a text");
            if (Result(id, method.Value.GetString()!, Member(message, "params")) is { } result) Send(Message(id, "result", result));
        }
        catch (RefusedException refused) { Send(Refusal(id, refused)); }
        // Half of a surrogate pair, which is not a text.
        catch (InvalidOperationException) { Send(Refusal(id, new(NotARequest, "the message has a text that is not valid"))); }
    }

    /// <summary>A notification: nobody waits for an answer, not even to one that makes no sense.</summary>
    private void Notice(JsonElement message)
    {
        try
        {
            if (Member(message, "method") is { ValueKind: JsonValueKind.String } method && method.ValueEquals("notifications/cancelled")
                && Member(Member(message, "params"), "requestId") is { } given && Id(given) is { } id)
                open.TryRemove(id, out _);
        }
        catch (Exception e) when (e is RefusedException or InvalidOperationException) { }
    }

    /// <summary>The id as JSON, or null if it cannot be one. Equal ids give the same: "a/b" may also be written "a\/b".</summary>
    private static string? Id(JsonElement given) => given.ValueKind switch
    {
        JsonValueKind.String => JsonSerializer.Serialize(given.GetString()),
        JsonValueKind.Number when given.TryGetInt64(out var number) => $"{number}",
        _ => null
    };

    /// <summary>The result, or null where a worker will send it.</summary>
    private JsonObject? Result(string id, string method, JsonElement? parameters)
    {
        var modern = IsModern(parameters);
        switch (method)
        {
            case "server/discover" when modern:
                return Result(new() { ["supportedVersions"] = new JsonArray(Version), ["capabilities"] = Capabilities, ["instructions"] = Tools.Instructions }, modern, cacheable: true);
            case "server/discover":
                throw new RefusedException(WrongParameters, $"\"_meta\" has to have \"{Protocol}protocolVersion\"");
            case "initialize" when !modern:
                var asked = Member(parameters, "protocolVersion") is { ValueKind: JsonValueKind.String } text ? text.GetString() : null;
                var version = VersionsWithHandshake.Contains(asked) ? asked : VersionsWithHandshake[0];
                return new() { ["protocolVersion"] = version, ["capabilities"] = Capabilities, ["serverInfo"] = Name, ["instructions"] = Tools.Instructions };
            case "ping" when !modern:
                return [];
            case "tools/list":
                return Result(new() { ["tools"] = Tools.List() }, modern, cacheable: true);
            case "tools/call":
                var tool = Member(parameters, "name") is { ValueKind: JsonValueKind.String } name ? name.GetString()! : throw new RefusedException(WrongParameters, "\"name\" has to be the name of a tool");
                if (!Tools.Names.Contains(tool)) throw new RefusedException(WrongParameters, $"unknown tool: {tool}. The tools are {string.Join(", ", Tools.Names)}");
                var arguments = Member(parameters, "arguments");
                if (arguments is { ValueKind: not JsonValueKind.Object }) throw new RefusedException(WrongParameters, "\"arguments\" has to be a JSON object");
                var call = new Call(id, arguments?.GetRawText() ?? "{}", modern);
                if (!open.TryAdd(id, call)) throw new RefusedException(NotARequest, "another request with this id is not answered yet");
                if (Interlocked.Add(ref charactersWaiting, call.Request.Length) > MostWaiting)
                {
                    Interlocked.Add(ref charactersWaiting, -call.Request.Length);
                    open.TryRemove(id, out _);
                    throw new RefusedException(TooManyWait, "too many requests are waiting: ask again when some are answered");
                }
                waiting.Add(call);
                return null;
            default:
                throw new RefusedException(UnknownMethod, $"unknown method: {method}");
        }
    }

    private static JsonObject Capabilities => new() { ["tools"] = new JsonObject() };

    private static bool IsModern(JsonElement? parameters)
    {
        var meta = Member(parameters, "_meta");
        if (Member(meta, Protocol + "protocolVersion") is not { } version) return false;
        if (version.ValueKind != JsonValueKind.String) throw new RefusedException(WrongParameters, $"\"{Protocol}protocolVersion\" has to be a text");
        if (!version.ValueEquals(Version)) throw new RefusedException(UnknownVersion, "Unsupported protocol version", new JsonObject { ["supported"] = new JsonArray(Version), ["requested"] = version.GetString() });
        if (Member(meta, Protocol + "clientCapabilities") is not { ValueKind: JsonValueKind.Object }) throw new RefusedException(WrongParameters, $"\"_meta\" has to have \"{Protocol}clientCapabilities\"");
        return true;
    }

    /// <summary>A result with what the version of the request wants in it.</summary>
    private static JsonObject Result(JsonObject result, bool modern, bool cacheable = false)
    {
        if (!modern) return result;
        result["resultType"] = "complete";
        result["_meta"] = new JsonObject { [Protocol + "serverInfo"] = Name };
        // The same program always gives the same.
        if (cacheable) (result["ttlMs"], result["cacheScope"]) = (3_600_000, "public");
        return result;
    }

    private static JsonDocument Parsed(string line)
    {
        try { return JsonDocument.Parse(line); }
        catch (JsonException) { throw new RefusedException(NotJson, "the line is not valid JSON"); }
    }

    private static JsonElement? Member(JsonElement? of, string name)
    {
        if (of is not { ValueKind: JsonValueKind.Object } json) return null;
        JsonElement? found = null;
        foreach (var member in json.EnumerateObject())
            if (member.NameEquals(name))
                found = found is null ? member.Value : throw new RefusedException(NotARequest, $"\"{name}\" is there twice");
        return found;
    }

    private static JsonObject Refusal(string? id, RefusedException refused)
    {
        var error = new JsonObject { ["code"] = refused.Code, ["message"] = refused.Message };
        if (refused.Details is { } details) error["data"] = details;
        return Message(id, "error", error);
    }

    private static JsonObject Message(string? id, string kind, JsonObject value)
    {
        var message = new JsonObject { ["jsonrpc"] = "2.0" };
        // Where the id could not be read it is left out, as the schema of the protocol has it.
        if (id is not null) message["id"] = JsonNode.Parse(id);
        message[kind] = value;
        return message;
    }

    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private void Send(JsonObject message)
    {
        var line = message.ToJsonString(Plain) + "\n";
        try
        {
            lock (output)
            {
                output.Write(line);
                output.Flush();
            }
        }
        catch (Exception e) when (CommandLine.NobodyReads(e)) { ended.TrySetResult(CommandLine.NoAnswer); }
    }
}
