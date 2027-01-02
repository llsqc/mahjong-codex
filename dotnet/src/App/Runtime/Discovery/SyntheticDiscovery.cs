using MahjongCodex.App.Runtime.Contracts;
using MahjongCodex.WebStream;
using MahjongCodex.WebStream.Discovery;

namespace MahjongCodex.App.Runtime.Discovery;

public sealed class SyntheticDiscovery : ISyntheticDiscovery
{
    private readonly SemaphoreSlim gate = new(1);
    private readonly Dictionary<Guid, SyntheticLog> choices = [];
    private string? root;

    public async Task<IReadOnlyList<LogCandidate>> DiscoverAsync(string syntheticRoot, CancellationToken token)
    {
        await gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            choices.Clear();
            if (root != null && !string.Equals(root, syntheticRoot, StringComparison.Ordinal))
                throw new ArgumentException("pick_logs");
            var logs = await Task.Run(() => SyntheticLog.Scan(syntheticRoot, token), token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            root = syntheticRoot;
            List<LogCandidate> items = [];
            foreach (var log in logs)
            {
                Guid id = Guid.NewGuid();
                choices.Add(id, log);
                items.Add(new(id, $"合成会话 {items.Count + 1:D2} · {log.ScanSize} B"));
            }
            return items.AsReadOnly();
        }
        finally { gate.Release(); }
    }

    public async Task<ILogBinding> BindAsync(Guid candidateId, CancellationToken token)
    {
        await gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (!choices.TryGetValue(candidateId, out var log))
                throw new ArgumentException("invalid_selection");
            choices.Clear();
            log.Verify(token);
            return new Binding(candidateId, log);
        }
        finally { gate.Release(); }
    }

    // TASK-223 must inject this reader into Flow. Never reconstruct Tail from the verified path.
    public static Tail OpenTail(ILogBinding binding, CancellationToken token) =>
        binding is Binding selected ? selected.Log.OpenTail(token) : throw new ArgumentException("invalid_selection");

    private sealed class Binding(Guid id, SyntheticLog log) : ILogBinding
    {
        public Guid CandidateId => id;
        internal SyntheticLog Log => log;
        public ValueTask<string> VerifyPathAsync(CancellationToken token) => new(Log.Verify(token));
        public ValueTask DisposeAsync()
        {
            Log.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
