//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Runtime.InteropServices;
using System.Text;
using AngouriMath.Kernel.Json;
using AngouriMath.Kernel.Mcp;
using Microsoft.Win32.SafeHandles;

const string Help = """
    amcheck: checks a mathematical claim, and says whether it is proved.

      amcheck '{"left": "e^pi", "relation": ">", "right": "pi^e"}'
      amcheck '{"polynomial": "x^3 - 2", "over": "real", "roots": ["(1, 2)"]}'
      amcheck '{"polynomial": "a*x - b", "over": "complex", "if": ["a != 0"], "roots": ["b/a"]}'
      amcheck '{"polynomial": "(x^2 - 2)*(x^3 - 2)", "over": "real", "roots": ["sqrt(2)", "-sqrt(2)", "(5/4, 13/10)"]}'
      amcheck '{"left": "sin(x)^2", "relation": "=", "right": "1 - cos(x)^2", "for_all": "x"}'
      amcheck '{"left": "sqrt(x^2)", "relation": "=", "right": "x", "for_all": "x", "if": ["x > 0"]}'
      amcheck '{"left": "x^4 + 1", "relation": ">", "right": "x", "for_all": "x"}'
      amcheck '{"left": "x^2", "relation": ">=", "right": "2", "solution": ["(-infinity, -sqrt(2)]", "[sqrt(2), infinity)"]}'
      amcheck '{"antiderivative": "x*ln(x) - x", "of": "ln(x)", "for_all": "x"}'
      amcheck '{"antiderivative": "arcsin(x/a)", "of": "1/sqrt(a^2 - x^2)", "for_all": ["x", "a"], "if": ["a > 0"]}'
      amcheck '{"integral_of": "ln(x)", "from": "1", "to": "e", "is": "1", "antiderivative": "x*ln(x) - x"}'
      amcheck '{"integral_of": "1/(1 + x^2)", "from": "-infinity", "to": "infinity", "is": "pi", "antiderivative": "arctan(x)"}'
      amcheck '{"integral_of": "1/x", "from": "1", "to": "infinity", "is": "none"}'
      amcheck '{"integral_of": "tan(x)", "from": "0", "to": "pi", "is": "none", "pole": "pi/2"}'
      amcheck < claims.txt    one request on each line, one answer on each line; empty lines are left out
      amcheck mcp             serves AI agents over the Model Context Protocol, on standard input and output

    The answer is JSON with a "status":
      proved      the claim is true
      refuted     the claim is false, and "reason" says why
      unknown     neither was proved; this does not mean that the claim is false
      declined    the request cannot be read or is too large, and "reason" says what is wrong
    "claim" is what was checked. Compare it with what you meant.
    "note" says how a request was read that had two arguments in one, or t in place of x.

    Exit code, and with several requests the highest of them:
      0  proved
      1  refuted
      2  unknown
      3  declined
      4  no answer: no request, wrong arguments, an error in this program, or nobody reads the answers
    """;

// UTF-8 whatever the console is set to. The protocol asks for it, and claims are ASCII.
var utf8 = new UTF8Encoding(false);
var errors = IsOpen(2) ? Console.Error : TextWriter.Null;
if (!IsOpen(1))
{
    errors.WriteLine("amcheck: standard output is closed, so nobody can read an answer.");
    return CommandLine.NoAnswer;
}
var output = new StreamWriter(StandardOutput(), utf8);
switch (args)
{
    case ["mcp"]:
        return new Server(Input(), output, errors, Check).Run();
    case ["--help" or "-h"]:
        Console.WriteLine(Help);
        return 0;
    case [var request] when !request.StartsWith('-'):
        return WithStack(() => new CommandLine(output, errors, Check).Run(request));
    case [] when Console.IsInputRedirected:
        return WithStack(() => new CommandLine(output, errors, Check).Run(Input()));
    default:
        errors.WriteLine(Help);
        return CommandLine.NoAnswer;
}

// What is only a convenience for language models is done here and not in the kernel. The "claim" in the answer is still that of the kernel.
static string Check(string request) => RunTogether.Check(request, apart => AnotherVariable.Check(apart, withX => Reasons.Check(withX, asked => RoundedRoots.Check(asked, Claims.Check))));

static int WithStack(Func<int> run)
{
    var code = CommandLine.NoAnswer;
    var thread = new Thread(() => code = run(), CommandLine.Stack);
    thread.Start();
    thread.Join();
    return code;
}

LineReader Input() => new(IsOpen(0) ? new StreamReader(new PatientStream(Console.OpenStandardInput()), utf8) : TextReader.Null);

// Where the program was started with one of its three streams closed, .NET has opened something of its own under that number, and reading
// from it would never end. What .NET opens is marked to be closed when another program starts, and what we were given cannot be.
static bool IsOpen(int stream)
{
    const int GetFlags = 1, ClosedOnStart = 1;
    if (OperatingSystem.IsWindows()) return true;
    var flags = fcntl(stream, GetFlags);
    return flags >= 0 && (flags & ClosedOnStart) == 0;
}

[DllImport("libc")] static extern int fcntl(int stream, int command);

// The stream of Console says nothing when a pipe is closed at the other end, and the program would work on for nobody.
// A FileStream does say so. But it writes to a file from a position of its own, and so over what another program writes.
static Stream StandardOutput()
{
    if (OperatingSystem.IsWindows()) return Console.OpenStandardOutput();
    try
    {
        var pipe = new FileStream(new SafeFileHandle(1, ownsHandle: false), FileAccess.Write, bufferSize: 0);
        if (!pipe.CanSeek) return new PatientStream(pipe);
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
    return Console.OpenStandardOutput();
}
