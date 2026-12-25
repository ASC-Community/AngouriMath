//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json;

namespace AngouriMath.Kernel.Mcp;

/// <summary>Requests from an argument or from lines, and one line of JSON for each. The exit code is the highest that any of them gives.</summary>
internal sealed class CommandLine(TextWriter output, TextWriter errors, Func<string, string> check)
{
    public const int NoAnswer = 4;

    /// <summary>The room for calls inside of each other, in bytes, for each thread that asks the kernel.</summary>
    /// <remarks>Where it is nearly full, the kernel answers "unknown". Systems give from 0.5 to 8 MB, and the answer must not depend on that.</remarks>
    public const int Stack = 8 << 20;

    public int Run(string request)
    {
        try { return Answer(request); }
        catch (Exception e) when (NobodyReads(e)) { return NoAnswer; }
    }

    public int Run(LineReader input)
    {
        int? highest = null;
        while (true)
        {
            string? line;
            try { if (!input.Next(out line)) break; }
            catch (IOException e)
            {
                errors.WriteLine($"amcheck: the input cannot be read: {e.Message}");
                return NoAnswer;
            }
            if (line is not null && string.IsNullOrWhiteSpace(line)) continue;
            try { highest = Math.Max(highest ?? 0, Answer(line)); }
            catch (Exception e) when (NobodyReads(e)) { return NoAnswer; }
        }
        // Without this a script whose first half fails would take "nothing was asked" for "all is proved".
        if (highest is null) errors.WriteLine("amcheck: there is no request on standard input. See amcheck --help.");
        return highest ?? NoAnswer;
    }

    private int Answer(string? request)
    {
        string answer;
        int code;
        try
        {
            answer = request is null ? $$"""{"status":"declined","reason":"the request is longer than {{LineReader.Longest}} characters"}""" : check(request);
            code = Status(answer) switch { "proved" => 0, "refuted" => 1, "unknown" => 2, "declined" => 3, _ => NoAnswer };
        }
        catch (Exception e)
        {
            errors.WriteLine(e);
            (answer, code) = ("""{"status":"failed","reason":"an error in this program: nothing was found out about the claim"}""", NoAnswer);
        }
        output.Write(answer + "\n");
        output.Flush();
        return code;
    }

    /// <summary>What a write throws when the pipe is closed at the other end, and when there was no output from the start.</summary>
    public static bool NobodyReads(Exception e) => e is IOException or UnauthorizedAccessException;

    public static string? Status(string answer)
    {
        using var json = JsonDocument.Parse(answer);
        return json.RootElement.GetProperty("status").GetString();
    }
}
