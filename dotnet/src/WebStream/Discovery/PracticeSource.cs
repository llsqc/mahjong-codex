namespace MahjongCodex.WebStream.Discovery;

// Metadata only until explicit selection. Keep the original stamps, even if the name is reused.
public sealed class PracticeSource
{
    private readonly SessionFile source;
    private int opened;
    private PracticeSource(SessionFile source) => this.source = source;
    public string Path => source.CandidatePath;
    public DateTime LastWriteUtc => source.LastWriteUtc;
    public long Size => source.ScanSize;

    public static IReadOnlyList<PracticeSource> Discover(string logs, CancellationToken token) =>
        SessionFile.Scan(logs, token).Select(s => new PracticeSource(s))
            .OrderByDescending(s => s.LastWriteUtc).ThenBy(s => s.Path, StringComparer.Ordinal).ToArray();

    public Tail Open()
    {
        if (Interlocked.Exchange(ref opened, 1) != 0) throw new IOException("already_selected");
        return new Tail(source, appendOnly: true);
    }
}
