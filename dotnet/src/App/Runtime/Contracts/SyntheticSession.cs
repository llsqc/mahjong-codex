using MahjongCodex.App.UI;
using MahjongCodex.Codex;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;

namespace MahjongCodex.App.Runtime.Contracts;

// One discovery instance per explicitly authorized synthetic root. Ids are
// opaque, scoped to that inventory. Label must contain no path or identity.
public sealed record LogCandidate(Guid Id, string Label);

public interface ISyntheticDiscovery
{
    Task<IReadOnlyList<LogCandidate>> DiscoverAsync(string syntheticRoot, CancellationToken token);
    Task<ILogBinding> BindAsync(Guid candidateId, CancellationToken token);
}

public interface ILogBinding : IAsyncDisposable
{
    Guid CandidateId { get; }

    // Recheck root, directory and file identity before opening and each poll.
    // Only the host may consume the result. Never persist or display it.
    ValueTask<string> VerifyPathAsync(CancellationToken token);
}

// Pass Clock and Timers from the same origin to OfflineHost and DesktopSession.
// Connect creates a new simulated peer on demand, owned by DecisionClient.
public sealed record SessionServices(IClock Clock, TimeProvider Timers, Func<ISimulatedTransport> Connect);

public enum RevocationReason { Superseded, Expired, LostFocus, Disconnected, Reset, Stopped }

public interface ISessionDisplay : IDisplaySink
{
    // Null key clears the whole generation. Ignore stale generations/keys.
    void Revoke(TableSession session, DecisionKey? key, RevocationReason reason);
}

// Dispatcher-owned. Attach once before starting. Publish via DesktopSession
// and the attached sink on that same dispatcher, including on cancellation.
public interface ISyntheticSession : IAsyncDisposable
{
    TableSession? Current { get; }
    DesktopSession AttachDisplay(string isolatedSettingsFile, ISessionDisplay sink);

    // Takes ownership of binding even on failure. Retire the previous generation
    // before publishing the new one. The token covers the entire generation.
    Task<TableSession> StartAsync(ILogBinding binding, string format, CancellationToken lifetime);
    Task StopAsync(TableSession session);
}
