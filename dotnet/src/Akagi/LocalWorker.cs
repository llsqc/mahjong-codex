using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using MahjongCodex.Domain;

[assembly: InternalsVisibleTo("MahjongCodex.Akagi.Tests")]

namespace MahjongCodex.Akagi;

internal interface IChild : IDisposable
{
    bool Exited { get; }
    Stream Input { get; }
    Stream Output { get; }
}

internal sealed class Resident : IChild
{
    private readonly Process process;

    public Resident(string executable)
    {
        var info = new ProcessStartInfo(executable, "--resident")
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        process = Process.Start(info) ?? throw new WorkerException(AdapterFailure.Unavailable);
        _ = DrainAsync(process.StandardError.BaseStream);
    }

    private static async Task DrainAsync(Stream errors)
    {
        try { await errors.CopyToAsync(Stream.Null).ConfigureAwait(false); }
        catch (Exception e) when (e is IOException or ObjectDisposedException) { }
    }

    public bool Exited => process.HasExited;
    public Stream Input => process.StandardInput.BaseStream;
    public Stream Output => process.StandardOutput.BaseStream;

    public void Dispose()
    {
        try
        {
            if (!Exited) process.Kill();
            process.WaitForExit();
        }
        finally { process.Dispose(); }
    }
}

public sealed class LocalWorker : ILocalWorker
{
    private readonly Func<IChild> start;
    private readonly IClock clock;
    private readonly Func<TableSnapshot, ReplayContext?> context;
    private readonly TimeProvider timers;
    private readonly SemaphoreSlim gate = new(1);
    private readonly CancellationTokenSource closed = new();
    private IChild? child;
    private TableSession? session;
    private long serial;
    private Task cleanup = Task.CompletedTask;

    public LocalWorker(string executable, IClock clock, Func<TableSnapshot, ReplayContext?> context)
        : this(() => new Resident(executable), clock, context, TimeProvider.System)
    {
        if (!Path.IsPathFullyQualified(executable)) throw new ArgumentException(nameof(executable));
    }

    internal LocalWorker(Func<IChild> start, IClock clock, Func<TableSnapshot, ReplayContext?> context,
        TimeProvider? timers = null)
    {
        this.start = start;
        this.clock = clock;
        this.context = context;
        this.timers = timers ?? TimeProvider.System;
    }

    public async ValueTask<BoundReference?> AnalyzeAsync(TableSnapshot turn, CancellationToken cancellationToken)
    {
        if (closed.IsCancellationRequested) throw new ObjectDisposedException(nameof(LocalWorker));
        cancellationToken.ThrowIfCancellationRequested();
        if (turn.Session.Source is not (TableSourceKind.SteamVision or TableSourceKind.AkagiDirect) || !turn.PrefixComplete ||
            turn.Prefix.IsEmpty || turn.Key == null || !turn.IsCurrent(turn.Key, clock, cancellationToken))
            return null;

        var now = clock.Now;
        var limit = TimeSpan.FromMilliseconds(1500);
        var left = turn.Deadline - now;
        if (left <= TimeSpan.Zero) return null;
        var duration = left < limit ? left : limit;
        using var timeout = new CancellationTokenSource(duration, timers);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, closed.Token, timeout.Token);
        var token = linked.Token;
        void CheckBudget()
        {
            token.ThrowIfCancellationRequested();
            if (clock.Now - now >= duration) throw new WorkerException(AdapterFailure.Timeout);
        }

        bool acquired = false;
        try
        {
            await gate.WaitAsync(token).ConfigureAwait(false);
            acquired = true;
            CheckBudget();
            var replay = context(turn) ?? throw new WorkerException(AdapterFailure.Unsupported);
            var request = Protocol.Frame(++serial, turn, replay);
            CheckBudget();
            if (session != turn.Session || child?.Exited == true) Stop();
            if (child == null)
            {
                await cleanup.WaitAsync(token).ConfigureAwait(false);
                CheckBudget();
                var launch = Task.Run(start, token);
                try { child = await launch.WaitAsync(token).ConfigureAwait(false); }
                catch (OperationCanceledException)
                {
                    cleanup = DisposeLateAsync(launch);
                    throw;
                }
                session = turn.Session;
            }
            CheckBudget();
            var current = child;
            // Redirected Windows pipes can block even on writes. Kill before closing handles.
            var io = Task.Run(() => Exchange(current, request), token);
            byte[] line;
            try { line = await io.WaitAsync(token).ConfigureAwait(false); }
            catch (OperationCanceledException)
            {
                // Once killed, a blocked pipe may still complete with a broken-pipe error.
                _ = ObserveAsync(io);
                throw;
            }
            CheckBudget();
            var result = Protocol.Parse(line, serial, turn);
            CheckBudget();
            if (!turn.Accepts(result, clock, token)) throw new WorkerException(AdapterFailure.Timeout);
            return result;
        }
        catch (Exception e)
        {
            if (acquired) Stop();
            cancellationToken.ThrowIfCancellationRequested();
            closed.Token.ThrowIfCancellationRequested();
            if (timeout.IsCancellationRequested) throw new WorkerException(AdapterFailure.Timeout);
            if (e is IOException or Win32Exception or UnauthorizedAccessException)
                throw new WorkerException(AdapterFailure.Unavailable);
            if (e is JsonException or FormatException or KeyNotFoundException or InvalidOperationException)
                throw new WorkerException(AdapterFailure.Invalid);
            throw;
        }
        finally { if (acquired) gate.Release(); }
    }

    private static async Task ObserveAsync(Task io) =>
        await io.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

    private static async Task DisposeLateAsync(Task<IChild> launch)
    {
        IChild late;
        try { late = await launch.ConfigureAwait(false); }
        catch (Exception) { return; } // Launch already abandoned, no child to reap.
        DisposeChild(late);
    }

    private static byte[] Exchange(IChild child, byte[] request)
    {
        child.Input.Write(request);
        child.Input.WriteByte((byte)'\n');
        child.Input.Flush();
        var line = new byte[65536];
        int count = 0;
        while (count < line.Length)
        {
            int read = child.Output.Read(line, count, line.Length - count);
            if (read == 0) throw new WorkerException(count == 0 ? AdapterFailure.Unavailable : AdapterFailure.Invalid);
            int end = Array.IndexOf(line, (byte)'\n', count, read);
            count += read;
            if (end < 0) continue;
            if (end != count - 1) throw new WorkerException(AdapterFailure.Invalid);
            if (child.Exited) throw new WorkerException(AdapterFailure.Unavailable);
            return line[..end];
        }
        throw new WorkerException(AdapterFailure.Invalid);
    }

    private void Stop()
    {
        var previous = child;
        child = null;
        DisposeChild(previous);
    }

    private static void DisposeChild(IChild? previous)
    {
        try { previous?.Dispose(); }
        catch (Exception e) when (e is IOException or Win32Exception or InvalidOperationException)
        {
            throw new WorkerException(AdapterFailure.Unavailable);
        }
    }

    public async ValueTask DisposeAsync()
    {
        closed.Cancel();
        await gate.WaitAsync().ConfigureAwait(false);
        try
        {
            Stop();
            await cleanup.ConfigureAwait(false);
        }
        finally { gate.Release(); }
    }
}
