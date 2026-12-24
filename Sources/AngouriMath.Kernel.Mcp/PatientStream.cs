//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Kernel.Mcp;

/// <summary>Standard input or output, for the case that another program which shares it has set it to give an error where it would wait.</summary>
internal sealed class PatientStream(Stream stream) : Stream
{
    // A piece of this size goes into a pipe as a whole or not at all, so that after an error it can be written again.
    private const int Piece = 512;

    public override int Read(byte[] buffer, int offset, int count)
    {
        while (true)
            try { return stream.Read(buffer, offset, count); }
            catch (IOException e) when (WouldWait(e)) { Thread.Sleep(5); }
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        for (var end = offset + count; offset < end;)
            try
            {
                var piece = Math.Min(Piece, end - offset);
                stream.Write(buffer, offset, piece);
                offset += piece;
            }
            catch (IOException e) when (WouldWait(e)) { Thread.Sleep(5); }
    }

    // EAGAIN, under Linux and under macOS.
    private static bool WouldWait(IOException e) => e.HResult is 11 or 35;

    public override void Flush() => stream.Flush();
    public override bool CanRead => stream.CanRead;
    public override bool CanWrite => stream.CanWrite;
    public override bool CanSeek => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
}
