using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using MahjongCodex.Domain;

namespace MahjongCodex.Codex.Transport;

/// <summary>Owns an already started, exclusively redirected process after successful construction.</summary>
public sealed class StdioTransport : ISimulatedTransport, IAsyncDisposable
{
    public const int MaxBytes = 1024 * 1024;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private readonly Process child;
    private readonly Stream input, output;
    private readonly Task drain;
    private readonly Lazy<Task> cleanup;
    private readonly byte[] buffer = new byte[8192];
    private int offset, end, reading, writing;

    public StdioTransport(Process process)
    {
        ArgumentNullException.ThrowIfNull(process);
        if (process.StartInfo is not { UseShellExecute: false, RedirectStandardInput: true,
                RedirectStandardOutput: true, RedirectStandardError: true })
            throw new CodexFailure(AdapterFailure.Unsupported, "pipes_required");
        child = process;
        input = child.StandardInput.BaseStream;
        output = child.StandardOutput.BaseStream;
        drain = child.StandardError.BaseStream.CopyToAsync(Stream.Null);
        cleanup = new(() => Task.Run(ReapAsync));
    }

    // Cancellation of a synchronous OS pipe may not interrupt an in-flight read/write.
    // Terminate the peer first, then dispose handles off the DecisionClient caller's thread.
    public void Dispose() => _ = cleanup.Value;
    public ValueTask DisposeAsync() => new(cleanup.Value);

    private async Task ReapAsync()
    {
        using (child)
        using (child.StandardInput)
        using (child.StandardOutput)
        using (child.StandardError)
        {
            try { if (!child.HasExited) child.Kill(); }
            catch (InvalidOperationException) { }
            catch (Win32Exception) when (child.HasExited) { }
            await child.WaitForExitAsync().ConfigureAwait(false);
            try { await drain.ConfigureAwait(false); }
            catch (IOException) { }
        }
    }

    public Task WriteAsync(string line, CancellationToken token) =>
        RunAsync(true, async () =>
        {
            if (string.IsNullOrEmpty(line) || line.AsSpan().ContainsAny('\r', '\n'))
                throw Invalid("invalid_frame");
            if (line.Length > MaxBytes || Utf8.GetByteCount(line) > MaxBytes)
                throw Invalid("frame_too_large");
            var bytes = Utf8.GetBytes(line + "\n");
            await input.WriteAsync(bytes, token).ConfigureAwait(false);
            return true;
        }, token);

    public Task<string?> ReadAsync(CancellationToken token) =>
        RunAsync(false, () => ReadFrameAsync(token), token);

    private async Task<T> RunAsync<T>(bool write, Func<Task<T>> operation, CancellationToken token)
    {
        if (Interlocked.Exchange(ref (write ? ref writing : ref reading), 1) != 0)
            throw Invalid("concurrent_io");
        using var registration = token.Register(Dispose);
        try
        {
            token.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(cleanup.IsValueCreated, this);
            var result = await operation().ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            return result;
        }
        catch (Exception e)
        {
            Dispose();
            token.ThrowIfCancellationRequested();
            if (e is EncoderFallbackException or DecoderFallbackException) throw Invalid("invalid_utf8");
            if (e is IOException or ObjectDisposedException)
                throw new CodexFailure(AdapterFailure.Unavailable, "transport_error");
            throw;
        }
        finally
        {
            if (write) Volatile.Write(ref writing, 0);
            else Volatile.Write(ref reading, 0);
        }
    }

    private static CodexFailure Invalid(string code) => new(AdapterFailure.Invalid, code);

    private async Task<string?> ReadFrameAsync(CancellationToken token)
    {
        using var frame = new MemoryStream();
        while (true)
        {
            if (offset == end)
            {
                offset = 0;
                end = await output.ReadAsync(buffer, token).ConfigureAwait(false);
                if (end == 0)
                {
                    Dispose();
                    if (frame.Length != 0) throw Invalid("truncated_frame");
                    return null;
                }
            }

            int lf = Array.IndexOf(buffer, (byte)'\n', offset, end - offset);
            int count = (lf < 0 ? end : lf) - offset;
            if (frame.Length + count > MaxBytes + 1) throw Invalid("frame_too_large");
            frame.Write(buffer, offset, count);
            offset += count;
            var bytes = frame.GetBuffer();
            int size = (int)frame.Length;
            bool cr = size > 0 && bytes[size - 1] == '\r';
            if (size > MaxBytes && !cr) throw Invalid("frame_too_large");
            if (lf < 0) continue;
            offset++;
            if (cr) size--;
            if (size == 0 || bytes.AsSpan(0, size).Contains((byte)'\r')) throw Invalid("invalid_frame");
            return Utf8.GetString(bytes, 0, size);
        }
    }
}
