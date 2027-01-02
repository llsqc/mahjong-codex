using System.Text.Json;
using MahjongCodex.Domain;
using static MahjongCodex.Domain.AdapterFailure;

namespace MahjongCodex.Codex;

// One simulated JSON line per operation. Dispose must abort pending I/O without blocking.
public interface ISimulatedTransport : IDisposable
{
    Task WriteAsync(string line, CancellationToken token);
    Task<string?> ReadAsync(CancellationToken token);
}

public sealed class CodexFailure(AdapterFailure kind, string code) : Exception(code)
{
    public AdapterFailure Kind { get; } = kind;
    public string Code => Message;
}

// Scope one instance to one TableSession. The scheduler supplies its absolute monotonic deadline.
public sealed class DecisionClient(Func<ISimulatedTransport> connect, IClock clock, TimeProvider timers,
    Func<Request, TimeSpan> deadline, bool compact = false) : ICodexClient, IDisposable
{
    internal Action<string[]>? DisableServers { get; init; }
    private readonly Dictionary<string, string> latest = new();
    private readonly HashSet<string> threads = [];
    private ISimulatedTransport? peer;
    private string? previous;
    private int sequence;
    private readonly object gate = new();
    private bool busy;
    private readonly CancellationTokenSource lifetime = new();
    public TimeSpan? FirstMessage { get; private set; }
    public TimeSpan Elapsed { get; private set; }
    public string? FailureCode { get; private set; }
    public bool TurnSent { get; private set; }

    public void Dispose()
    {
        lifetime.Cancel();
        lock (gate)
        {
            if (!busy) Drop();
        }
    }

    private void Drop()
    {
        previous = null;
        threads.Clear();
        sequence = 0;
        var closing = peer;
        peer = null;
        closing?.Dispose();
    }

    private void Reserve(string id)
    {
        int split = id.LastIndexOf('/');
        string hand = id[..split], number = id[(split + 1)..].TrimStart('0');
        if (latest.TryGetValue(hand, out var last) && (number.Length < last.Length ||
            (number.Length == last.Length && string.CompareOrdinal(number, last) <= 0)))
            throw new CodexFailure(Invalid, "duplicate_or_stale");
        latest[hand] = number;
    }

    // Uses the same monotonic clock as AskAsync. Rechecking a warm peer never opens a thread.
    public async ValueTask WarmupAsync(TimeSpan absoluteDeadline, CancellationToken cancellationToken = default)
    {
        await RunAsync(null, absoluteDeadline, cancellationToken);
    }

    public async ValueTask<Answer> AskAsync(Request request, CancellationToken cancellationToken) =>
        (await RunAsync(request, null, cancellationToken))!;

    private async ValueTask<Answer?> RunAsync(Request? request, TimeSpan? warmDeadline, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            if (busy) throw new CodexFailure(Invalid, "busy");
            if (lifetime.IsCancellationRequested) throw new CodexFailure(Cancelled, "cancelled");
            busy = true;
        }
        var start = clock.Now;
        FailureCode = null;
        TurnSent = false;
        FirstMessage = null;
        bool active = false;
        try
        {
            if (warmDeadline is not TimeSpan end)
            {
                if (request is null || request.State.Hand.Contains(null)) throw new CodexFailure(Invalid, "invalid_request");
                Reserve(request.DecisionId);
                end = deadline(request);
            }
            using var cancel = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, lifetime.Token);
            cancel.Token.ThrowIfCancellationRequested();
            var now = clock.Now;
            if (end <= now) throw new CodexFailure(AdapterFailure.Timeout, "timeout");
            var remaining = end - now;
            if (remaining.TotalMilliseconds > uint.MaxValue - 1) throw new CodexFailure(Invalid, "invalid_request");
            using var timeout = new CancellationTokenSource(remaining, timers);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancel.Token, timeout.Token);
            void Guard()
            {
                linked.Token.ThrowIfCancellationRequested();
                if (clock.Now >= end) throw new CodexFailure(AdapterFailure.Timeout, "timeout");
            }

            Guard();
            active = true;
            bool cold = peer is null;
            peer ??= connect();
            var rpc = new Protocol(peer, linked.Token, Guard, () => ++sequence, clock);
            if (cold && await rpc.Initialize() is { Length: > 0 } enabled)
            {
                if (DisableServers == null) throw new CodexFailure(Unsupported, "mcp_enabled");
                Drop();
                DisableServers(enabled);
                Guard();
                peer = connect();
                rpc = new Protocol(peer, linked.Token, Guard, () => ++sequence, clock);
                if ((await rpc.Initialize()).Length != 0) throw new CodexFailure(Unsupported, "mcp_enabled");
            }
            await rpc.CheckAccess(cold);
            Answer? answer = null;
            if (request != null)
            {
                previous = await rpc.OpenThread(previous, threads);
                var parameters = Protocol.Parameters(request, previous, compact);
                var sentAt = clock.Now;
                answer = await rpc.Infer(request, previous, parameters, () => TurnSent = true,
                    at => FirstMessage ??= at - sentAt);
            }
            Guard();
            active = false;
            return answer;
        }
        catch (CodexFailure ex) { FailureCode = ex.Code; throw; }
        catch (OperationCanceledException)
        {
            throw cancellationToken.IsCancellationRequested || lifetime.IsCancellationRequested
                ? new CodexFailure(Cancelled, "cancelled") : new CodexFailure(AdapterFailure.Timeout, "timeout");
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
            throw new CodexFailure(Unavailable, "transport_error");
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new CodexFailure(Invalid, "invalid_rpc");
        }
        finally
        {
            try
            {
                if (active) Drop();
                Elapsed = clock.Now - start;
            }
            finally
            {
                lock (gate)
                {
                    busy = false;
                    if (lifetime.IsCancellationRequested) Drop();
                }
            }
        }
    }
}
