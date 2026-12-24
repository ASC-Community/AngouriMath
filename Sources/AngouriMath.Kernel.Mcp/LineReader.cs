//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text;

namespace AngouriMath.Kernel.Mcp;

/// <summary>Reads lines. Of a line that is too long nothing is kept, so that nobody can fill the memory.</summary>
internal sealed class LineReader(TextReader input)
{
    /// <summary>Room for a polynomial and 100 roots of 2000 characters each. The kernel reads no longer text and no higher degree.</summary>
    public const int Longest = 250_000;

    private readonly char[] buffer = new char[4096];
    private int at, end;

    /// <summary>Whether there is a next line. Its text is null where it is too long.</summary>
    public bool Next(out string? text)
    {
        var line = new StringBuilder();
        var length = 0L;
        var ended = false;
        while (!ended && (at < end || Fill()))
        {
            var newLine = Array.IndexOf(buffer, '\n', at, end - at);
            ended = newLine >= 0;
            var part = (ended ? newLine : end) - at;
            length += part;
            if (length <= Longest) line.Append(buffer, at, part);
            at += ended ? part + 1 : part;
        }
        text = length <= Longest ? line.ToString() : null;
        return ended || length > 0;
    }

    private bool Fill()
    {
        at = 0;
        end = input.Read(buffer);
        return end > 0;
    }
}
