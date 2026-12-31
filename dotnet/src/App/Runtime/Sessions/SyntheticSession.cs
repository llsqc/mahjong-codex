using MahjongCodex.App.Runtime.Contracts;
using MahjongCodex.App.Runtime.Discovery;
using MahjongCodex.App.UI;
using MahjongCodex.Desktop;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using MahjongCodex.WebStream;

namespace MahjongCodex.App.Runtime.Sessions;

/// <summary>Call on the owning dispatcher. Each start consumes one explicit selection.</summary>
public sealed class SyntheticSession : ISyntheticSession
{
    private readonly OfflineHost host;
    private readonly TimeProvider timers;
    private readonly bool warmup;
    private readonly SemaphoreSlim transitions = new(1);
    private ISessionDisplay? sink;
    private CancellationTokenSource? stop;
    private Task reader = Task.CompletedTask;
    private bool disposed;
    public TableSession? Current => host.Session;

    public SyntheticSession(SessionServices services, bool warmup = false)
    {
        timers = services.Timers;
        this.warmup = warmup;
        // Host delivery is already on the dispatcher. Render inline within the final budget check.
        var model = new ShellViewModel(services.Clock, render => render());
        host = new(model, services.Clock, timers, services.Connect);
    }

    private sealed class Display(OfflineHost host, ISessionDisplay sink) : IDisplaySink
    {
        public void Present(DisplaySnapshot snapshot) => sink.Present(
            host.Unconfirmed && snapshot.Turn != null ? snapshot with { Status = "参考未确认" } : snapshot);
    }

    public DesktopSession AttachDisplay(string isolatedSettingsFile, ISessionDisplay sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        var desktop = host.AttachDisplay(isolatedSettingsFile,
            () => Current is { } table ? StopAsync(table) : Task.CompletedTask);
        desktop.Attach(new Display(host, sink));
        this.sink = sink;
        return desktop;
    }

    public async Task<TableSession> StartAsync(ILogBinding binding, string format, CancellationToken lifetime)
    {
        ArgumentNullException.ThrowIfNull(binding);
        await transitions.WaitAsync();
        Tail? tail = null;
        try
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (sink == null) throw new InvalidOperationException("display_required");
            await RetireAsync();
            lifetime.ThrowIfCancellationRequested();
            if (format is not ("east_only" or "hanchan")) throw new ArgumentException("format");
            tail = await Task.Run(async () =>
            {
                await binding.VerifyPathAsync(lifetime);
                return SyntheticDiscovery.OpenTail(binding, lifetime);
            }, lifetime);
            await host.BindSelectedAsync(tail, format, warmup, lifetime);
            lifetime.ThrowIfCancellationRequested();
            var table = host.Session ?? throw new InvalidOperationException("bind_failed");
            await host.FocusAsync(table, true);
            stop = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
            reader = ReadAsync(binding, table, stop.Token);
            return table;
        }
        catch
        {
            if (Current is { } table) await host.StopAsync(table);
            if (tail != null) await tail.DisposeAsync();
            await binding.DisposeAsync();
            throw;
        }
        finally { transitions.Release(); }
    }

    private async Task ReadAsync(ILogBinding binding, TableSession table, CancellationToken token)
    {
        var reason = RevocationReason.Stopped;
        try
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();
                await host.PollSelectedAsync(table, binding, sink, token);
                await Task.Delay(TimeSpan.FromMilliseconds(50), timers, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception) { reason = RevocationReason.Disconnected; }
        finally
        {
            try { sink!.Revoke(table, null, reason); }
            finally
            {
                try { await host.StopAsync(table); }
                finally { await binding.DisposeAsync(); }
            }
        }
    }

    private async Task RetireAsync()
    {
        stop?.Cancel();
        try { await reader; }
        finally
        {
            stop?.Dispose();
            stop = null;
            reader = Task.CompletedTask;
        }
    }

    public async Task StopAsync(TableSession session)
    {
        await transitions.WaitAsync();
        try
        {
            if (Current == session || Current == null) await RetireAsync();
        }
        finally { transitions.Release(); }
    }

    public async ValueTask DisposeAsync()
    {
        await transitions.WaitAsync();
        try
        {
            if (disposed) return;
            disposed = true;
            try { await RetireAsync(); }
            finally { await host.DisposeAsync(); }
        }
        finally { transitions.Release(); }
    }
}
