using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using MahjongCodex.App.Runtime.Contracts;
using MahjongCodex.App.Runtime.Discovery;
using MahjongCodex.Domain;
using Microsoft.Win32.SafeHandles;

namespace MahjongCodex.App;

public partial class App
{
    static partial void ConfigureSynthetic(ref Func<CancellationToken, Task>? entry) => entry = RunBuiltInAsync;

    private static async Task RunBuiltInAsync(CancellationToken token)
    {
        await using var source = new BuiltInLog();
        var timers = TimeProvider.System;
        await ShowSyntheticAsync(source.Root, source,
            new(new MonotonicClock(timers), timers, () => new SimulatedPeer()), source.Start, token);
    }
}

// One dispatcher, one private writer. Never reopen a selected path for writing.
internal sealed class BuiltInLog : ISyntheticDiscovery, IAsyncDisposable
{
    private readonly SyntheticDiscovery discovery = new();
    private readonly string home = Path.Combine(AppContext.BaseDirectory, $"simulation-{Guid.NewGuid():N}");
    internal string Root => Path.Combine(home, "logs");
    private string Folder => Path.Combine(Root, "sample");
    private readonly FileStream writer;
    private readonly List<SafeFileHandle> pins = [];
    private readonly CancellationTokenSource shutdown = new();
    private Task pending = Task.CompletedTask;
    private ILogBinding? selected;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share,
        nint security, uint disposition, uint flags, nint template);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateDirectoryW(string path, nint security);

    internal BuiltInLog()
    {
        try
        {
            // Pin each ordinary parent without delete sharing before creating the next component.
            var drive = Path.GetPathRoot(home)!;
            if (drive.Length != 3 || new DriveInfo(drive).DriveType is not
                (DriveType.Fixed or DriveType.Removable or DriveType.Ram)) throw new IOException();
            var path = drive;
            foreach (var part in Folder[drive.Length..].Split(Path.DirectorySeparatorChar))
            {
                path = Path.Combine(path, part);
                if ((path == home || path == Root || path == Folder) && !CreateDirectoryW(path, 0)) throw new IOException();
                var pin = CreateFileW(path, 0, FileShare.ReadWrite, 0, 3, 0x02200000, 0);
                pins.Add(pin);
                if (pin.IsInvalid || File.GetAttributes(pin).HasFlag(FileAttributes.ReparsePoint))
                    throw new IOException();
            }
            writer = new(Path.Combine(Folder, "inspector.jsonl"), FileMode.CreateNew, FileAccess.Write,
                FileShare.Read, 1, FileOptions.DeleteOnClose);
        }
        catch
        {
            foreach (var pin in pins) pin.Dispose();
            throw;
        }
    }

    public async Task<IReadOnlyList<LogCandidate>> DiscoverAsync(string syntheticRoot, CancellationToken token)
    {
        if (syntheticRoot != Root)
            throw new InvalidOperationException();
        await pending.WaitAsync(token);
        token.ThrowIfCancellationRequested();
        selected = null;
        writer.SetLength(0);
        writer.Position = 0;
        var choices = await discovery.DiscoverAsync(Root, token);
        return choices.Count == 1 ? choices : [];
    }

    public async Task<ILogBinding> BindAsync(Guid candidateId, CancellationToken token)
    {
        var binding = await discovery.BindAsync(candidateId, token);
        try
        {
            if (await binding.VerifyPathAsync(token) != writer.Name) throw new IOException();
            return selected = binding;
        }
        catch { await binding.DisposeAsync(); throw; }
    }

    internal void Start(Guid id, string format, CancellationToken token)
    {
        if (selected is not { } binding || binding.CandidateId != id || format is not ("east_only" or "hanchan"))
            throw new InvalidOperationException();
        selected = null;
        pending = ProduceAsync(binding, token);
    }

    private async Task ProduceAsync(ILogBinding binding, CancellationToken lifetime)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(lifetime, shutdown.Token);
        var token = stop.Token;
        long stamp = 0;
        string Event(object data) => JsonSerializer.Serialize(new { kind = "mjai_event", ts_ms = ++stamp, @event = data }) + "\n";
        async Task Append(string lines)
        {
            await binding.VerifyPathAsync(token);
            token.ThrowIfCancellationRequested();
            writer.Write(Encoding.UTF8.GetBytes(lines));
        }

        try
        {
            // TASK-222 repeat prefix. Keep the reaction tied to this exact visible draw.
            var draw = new { type = "tsumo", actor = 0, pai = "5m" };
            var discard = new { type = "dahai", actor = 0, pai = "5m", tsumogiri = true };
            while (true)
            {
                await Append(Event(new { type = "start_game", id = 0 }) +
                    Event(new { type = "start_kyoku", bakaze = "E", kyoku = 1, oya = 0, honba = 0, kyotaku = 0,
                        scores = new[] { 25000, 25000, 25000, 25000 }, dora_marker = "9p",
                        tehais = new string[][] { ["1m","2m","4m","5mr","8m","3p","4p","6p","9p","6s","7s","P","P"], [], [], [] } }) +
                    Event(draw) + JsonSerializer.Serialize(new { kind = "bot_reaction", ts_ms = ++stamp,
                        actor_id = 0, trigger = draw, action = discard }) + "\n");
                await Task.Delay(4200, token);
                await Append(Event(discard));
                await Task.Delay(1200, token);
                await Append(Event(new { type = "end_kyoku" }) + Event(new { type = "end_game" }));
                await Task.Delay(300, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (IOException) { writer.Dispose(); } // Force the reader to revoke on its next identity check.
    }

    public async ValueTask DisposeAsync()
    {
        shutdown.Cancel();
        try { await pending; }
        finally
        {
            shutdown.Dispose();
            writer.Dispose();
            foreach (var pin in pins) pin.Dispose();
            foreach (var path in new[] { Folder, Root, home })
            {
                try { Directory.Delete(path); }
                catch (IOException) { break; }
                catch (UnauthorizedAccessException) { break; }
            }
        }
    }
}
