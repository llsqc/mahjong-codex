namespace MahjongCodex.WebStream.Discovery;

/// <summary>Opaque scan result. Only Verify exposes a path to the consuming host.</summary>
public sealed class SyntheticLog : IDisposable
{
    private readonly SessionFile source;
    private int opened;
    public long ScanSize => source.ScanSize;

    private SyntheticLog(SessionFile source) => this.source = source;

    public static IReadOnlyList<SyntheticLog> Scan(string root, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            return SessionFile.Scan(root, token).ConvertAll(file => new SyntheticLog(file));
        }
        catch (UnauthorizedAccessException) { throw new UnauthorizedAccessException("check_read"); }
        catch (Exception e) when (e is IOException or ArgumentException or NotSupportedException)
        {
            throw new IOException("pick_logs");
        }
    }

    public string Verify(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            string path = source.VerifiedPath();
            token.ThrowIfCancellationRequested();
            return path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Dispose();
            throw new IOException("stale");
        }
    }

    public Tail OpenTail(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (Interlocked.Exchange(ref opened, 1) != 0) throw new InvalidOperationException("already_open");
        try { return new Tail(source); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Dispose();
            throw new IOException("stale");
        }
    }

    public void Dispose() => source.Retire();
}
