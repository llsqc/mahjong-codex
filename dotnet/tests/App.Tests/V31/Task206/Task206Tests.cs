using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.App.UI;
using MahjongCodex.Desktop;
using MahjongCodex.Desktop.History;
using MahjongCodex.Desktop.Preferences;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using MahjongCodex.GameState;
using MahjongCodex.Parity;
using MahjongCodex.Replay;
using Xunit;
using MoveAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.App.Tests.V31.Task206;

public sealed class Task206Tests : IAsyncLifetime
{
    private readonly ManualClock clock = new();
    private readonly Queue<System.Action> queue = [];
    private readonly ShellViewModel shell;
    private readonly OfflineHost host;
    private readonly DesktopSession ui;
    private readonly string file;
    private readonly HistoryViewModel history;
    private readonly Sink sink = new();

    public Task206Tests()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root.Name != "dotnet") root = root.Parent!;
        file = Path.Combine(root.Parent!.FullName, "scratch", "206", Guid.NewGuid().ToString("N"), "settings.json");
        shell = new(clock, queue.Enqueue);
        host = new(shell, clock, TimeProvider.System, () => throw new InvalidOperationException());
        ui = host.AttachDisplay(file);
        history = new(ui.Commands);
        ui.Attach(sink, history);
    }

    private sealed class Sink : IDisplaySink
    {
        public DisplaySnapshot? Last;
        public void Present(DisplaySnapshot snapshot) => Last = snapshot;
    }

    public Task InitializeAsync() => Task.CompletedTask;
    public async Task DisposeAsync() => await host.DisposeAsync();

    private void Flush()
    {
        while (queue.TryDequeue(out var callback)) callback();
    }

    private TableSnapshot Start(TableSourceKind source = TableSourceKind.AkagiLog,
        string format = "east_only", long generation = 1)
    {
        var tracker = new Tracker(new(TableSourceKind.AkagiLog, generation), "test", format);
        var t = SyntheticMatch.Rows(format, clock).Take(3).Select(tracker.Feed).ToArray()[^1];
        shell.Bind(new(source, generation));
        shell.SetPresentation(true);
        return new(shell.Session!, t.Sequence, t.Sync, t.Live, t.State, t.Prefix, true,
            t.Key!.DecisionId, t.Legal, t.Deadline);
    }

    private static Advice Final(TableSnapshot t, AdviceSource source = AdviceSource.Cloud)
    {
        var actions = t.Legal!.Actions;
        var first = actions[0].Id;
        var reference = Reference.FromJson(JsonSerializer.Serialize(new
        {
            decision_id = t.Key!.DecisionId, action_id = first, ranked = new[] { first }
        }));
        return new(t.Key, actions[source == AdviceSource.Cloud ? 1 : 0], source, "合成核验",
            TimeSpan.Zero, new(t.Key, t.Session.Source == TableSourceKind.AkagiLog
                ? ReferenceSource.BotReaction : ReferenceSource.LocalWorker, reference));
    }

    [Theory]
    [InlineData(TableSourceKind.AkagiLog, "east_only")]
    [InlineData(TableSourceKind.AkagiLog, "hanchan")]
    [InlineData(TableSourceKind.SteamVision, "east_only")]
    [InlineData(TableSourceKind.SteamVision, "hanchan")]
    public void VerifiedPairTrialAndExpiry(TableSourceKind source, string format)
    {
        var t = Start(source, format);
        var port = ui.Begin(t, clock.Now, default);
        Assert.NotNull(port);
        Assert.Equal(DisplayMode.Compact, ui.Overlay.Mode);
        Assert.Null(ui.Begin(t, clock.Now, default));
        var result = Final(t);
        ui.Deliver(port, result);
        Assert.Null(ui.Current.Turn!.Primary);
        Flush();
        Assert.Equal(DisplayMode.Detailed, ui.Overlay.Mode);
        Assert.True(ui.Current.Turn!.HasDisagreement(clock.Now));
        Assert.Equal(format, sink.Last!.Position!.MatchFormat);
        var first = ui.Overlay.Panel!.Primary;
        ui.Commands.SelectTrial!.Execute(new TrialSelection(t.Key!, t.Legal!.Actions[0]));
        Assert.NotNull(ui.Current.Trial);
        Assert.Same(result.Action, ui.Current.Turn.Primary!.Action);
        Assert.Equal(first, ui.Overlay.Panel!.Primary);
        ui.Commands.ToggleLayout!.Execute(null);
        ui.Commands.ResetTrial!.Execute(null);
        Assert.Null(ui.Current.Trial);
        Assert.Equal(DisplayMode.Compact, ui.Overlay.Mode);
        clock.AdvanceTo(t.Deadline);
        ui.Tick();
        Assert.Null(sink.Last!.Turn);
        Assert.Null(ui.Current.Position);
        Assert.Null(ui.Overlay.Panel);
    }

    [Fact]
    public async Task StructuredShapesAndThreeRisks()
    {
        var t = Start();
        ui.Begin(t, clock.Now, default);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (ui.Current.Turn!.Candidates == null)
        {
            await Task.Delay(10, timeout.Token);
            ui.Tick();
        }
        var row = ui.Current.Turn.Candidates.Value.First(a => a.Action.Kind == "discard");
        Assert.NotNull(row.Shanten);
        Assert.NotNull(row.UnseenUpper);
        Assert.Equal(row.UnseenUpper, row.Improvements!.Value.Sum(i => i.Unseen));
        Assert.Equal(new[] { Opponent.Upper, Opponent.Across, Opponent.Lower }, row.Risks!.Value.Select(r => r.Seat));
        Assert.All(row.Risks.Value, r =>
        {
            Assert.NotNull(r.Text);
            Assert.NotNull(r.Estimate);
            Assert.NotNull(r.RiverEvidence);
        });
        Assert.Null(row.PointsRange);
        Assert.Null(row.PlacementGoal);
    }

    [Fact]
    public void OldCallbackCannotReplaceNewSessionOrFallback()
    {
        var old = Start();
        var stale = ui.Begin(old, clock.Now, default);
        ui.Deliver(stale, Final(old));
        var t = Start(TableSourceKind.SteamVision, generation: 2);
        var port = ui.Begin(t, clock.Now, default);
        Flush();
        Assert.Null(ui.Current.Turn!.Primary);
        ui.Deliver(stale, Final(old));
        ui.Deliver(port, Final(t, AdviceSource.Akagi));
        Flush();
        Assert.Null(ui.Current.Turn.Codex);
        Assert.Equal(AdviceSource.Akagi, ui.Current.Turn.Primary!.Source);
        Assert.Equal(DisplayMode.Compact, ui.Overlay.Mode);
        shell.SetPresentation(false);
        Assert.Null(ui.Current.Turn);
        shell.SetPresentation(true);
        Assert.Null(ui.Current.Position);
    }

    [Fact]
    public void LateCloudAndCancellation()
    {
        using var cancel = new CancellationTokenSource();
        var t = Start();
        ui.Deliver(ui.Begin(t, clock.Now, cancel.Token), Final(t));
        clock.AdvanceBy(TimeSpan.FromMilliseconds(3500));
        Flush();
        Assert.Null(ui.Current.Turn!.Primary);
        cancel.Cancel();
        ui.Tick();
        Assert.Null(ui.Current.Turn);
        Flush();
        Assert.Null(ui.Overlay.Panel);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void RiichiAndResponsePriority(int seat)
    {
        var t = Start();
        var state = JsonNode.Parse(t.State!.ToJson())!;
        state["riichi"]![seat] = true;
        ui.Begin(new(t.Session, 3, t.Sync, true, State.FromJson(state.ToJsonString()), t.Prefix,
            true, t.Key!.DecisionId, t.Legal, t.Deadline), clock.Now, default);
        Assert.Equal(DisplayMode.Detailed, ui.Overlay.Mode);
        var tracker = new Tracker(t.Session, "test", "east_only");
        var other = SyntheticMatch.Rows("east_only", clock).Take(4).Select(tracker.Feed).ToArray()[^1];
        ui.Begin(other, clock.Now, default);
        Assert.Equal(DisplayMode.Status, ui.Overlay.Mode);
        var pass = MoveAction.FromJson("""{"kind":"pass","id":"pass"}""");
        ui.Begin(new(t.Session, 5, t.Sync, true, other.State, other.Prefix, true,
            "test/1/5", new([pass], true, []), t.Deadline), clock.Now, default);
        Assert.False(ui.Current.Turn!.IsSelfTurn);
        Assert.True(ui.Current.Turn.IsResponse);
        Assert.Equal(DisplayMode.Detailed, ui.Overlay.Mode);
        ui.Begin(new(t.Session, 6, SyncStatus.Desynchronized, false), clock.Now, default);
        Assert.Null(ui.Overlay.Panel);
        Assert.Null(ui.Current.Position);
    }

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public async Task ReviewByEventAndHandInstance(string format)
    {
        var events = SyntheticMatch.Rows(format, clock).Select(r => r.Data.GetProperty("event")).ToArray();
        var index = (await ui.ReviewAsync("fixture", format, events))!;
        Assert.Equal(format == "east_only" ? 5 : 9, history.Groups.Length);
        Assert.Equal(index.Entries.Length, index.ByTrigger.Values.Distinct().Count());
        var key = index.ByTrigger[("fixture", 3)];
        Assert.Equal(1, key.Turn);
        Assert.Equal(key, history.Current!.Key);
        Assert.Equal("1z", index.Entries[0].Played!.Move.Tile!.Code);
        Assert.Contains(index.Entries[0].Played!, index.LegalByTurn[key].Actions);
        Assert.All(index.Entries, e => Assert.Null(e.Recommended));
        ui.Commands.SelectHistory!.Execute(index.Entries[^1].Key);
        Assert.Equal(index.Entries[^1].Key, history.Current!.Key);
        Assert.Null(ui.Current.Turn);
        Assert.Null(ui.Overlay.Panel);
        var second = await ui.ReviewAsync("other", format, events);
        Assert.NotEqual(key.Generation, second!.Entries[0].Key.Generation);
        ui.Commands.SelectHistory.Execute(key);
        Assert.Equal(second.Entries[0].Key, history.Current!.Key);
        await Assert.ThrowsAsync<ContractException>(() => ui.ReviewAsync("partial", format, events[..4]));
        Assert.Empty(history.Groups);
    }

    [Fact]
    public void PreferencesPersistWithoutActivation()
    {
        var p = PreferenceRules.Defaults with { Source = TableSourceKind.SteamVision,
            MatchFormat = "east_only", Layout = BaseLayout.Detailed, Opacity = .75 };
        ui.Commands.SavePreferences!.Execute(p);
        Assert.Equal(p, DesktopSettings.Load(file).ToPreferences());
        Assert.Equal(p, sink.Last!.Preferences);
        ui.Commands.ConfirmTarget!.Execute(p.Source);
        Assert.Null(host.Session);
        Assert.False(ui.Current.TargetConfirmed);
        File.WriteAllText(file, "{}");
        Assert.Throws<SettingsException>(() => ui.Commands.SavePreferences.Execute(p));
        Assert.Equal("{}", File.ReadAllText(file));
    }

    private sealed class InertWorker : ILocalWorker
    {
        public ValueTask<BoundReference?> AnalyzeAsync(TableSnapshot turn, CancellationToken token) =>
            throw new InvalidOperationException();
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public async Task HostRoutesWebAndVisionAndStops(string format)
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(file)!, "logs", "fixture"));
        var path = Path.Combine(dir.FullName, "inspector.jsonl");
        var rows = SyntheticMatch.Rows(format, clock).Take(4).Select(r => JsonSerializer.Serialize(
            new { kind = "mjai_event", ts_ms = r.Seq, @event = r.Data.GetProperty("event") }) + "\n").ToArray();
        File.WriteAllText(path, string.Concat(rows.Take(2)));
        await host.BindLogAsync(path, format);
        var web = Assert.IsType<TableSession>(host.Session);
        await host.FocusAsync(web, true);
        File.AppendAllText(path, rows[2]);
        await host.PollAsync(web);
        Assert.NotNull(host.ActiveKey);
        Assert.Equal(host.ActiveKey, sink.Last!.Turn!.Key);
        Assert.Same(host.Snapshot!.State, ui.Current.Position);
        Assert.Null(ui.Current.Turn!.Primary);
        File.AppendAllText(path, rows[3]);
        await host.PollAsync(web);
        Assert.Null(ui.Current.Turn);
        Assert.Equal(DisplayMode.Status, ui.Overlay.Mode);
        var position = host.Snapshot!.State!;
        await host.BindVisionAsync(new(42, 1, 2, 1), format, _ => new MemoryStream(), _ => new InertWorker());
        Assert.Null(sink.Last!.Position);
        var vision = Assert.IsType<TableSession>(host.Session);
        await host.FocusAsync(vision, true);
        await host.ObserveAsync(new(vision, 1, SyncStatus.Synchronized, true, position), null, clock.Now);
        Assert.Same(position, ui.Current.Position);
        await host.FocusAsync(web, false);
        Assert.Equal(vision, ui.Current.Session);
        await host.FocusAsync(vision, false);
        Assert.Null(ui.Current.Session);
        Assert.Null(ui.Overlay.Panel);
        await host.BindLogAsync(path, format);
        Assert.Equal(TableSourceKind.AkagiLog, ui.Current.Session!.Source);
        ui.Commands.Stop!.Execute(null);
        Assert.Null(host.Session);
        Assert.False(ui.Current.Connected);
    }

    [Fact]
    public void IncompleteEvidenceAndWrongReferenceStayEmpty()
    {
        var t = Start();
        ui.Begin(new(t.Session, 1, t.Sync, true, t.State, t.Prefix, true, t.Key!.DecisionId,
            t.Legal! with { Complete = false }, t.Deadline), clock.Now, default);
        Assert.Null(ui.Current.Turn);
        var port = ui.Begin(t, clock.Now, default);
        var bad = Final(t);
        ui.Deliver(port, bad with { Reference = bad.Reference! with { Source = ReferenceSource.LocalWorker } });
        Flush();
        Assert.Null(ui.Current.Turn!.Primary);
        Assert.Null(ui.Current.Turn.Akagi);
        shell.Unbind();
        Assert.Null(sink.Last!.Turn);
        Assert.Null(sink.Last.Position);
    }

    private sealed class FakeKeys : IHotkeyRegistrar
    {
        public Dictionary<string, System.Action> Active { get; } = [];
        public IDisposable? Register(string key, System.Action invoke)
        {
            if (key == "X" || !Active.TryAdd(key, invoke)) return null;
            return new Lease(() => Active.Remove(key));
        }
        private sealed class Lease(System.Action release) : IDisposable
        {
            public void Dispose() => release();
        }
    }

    [Fact]
    public void InMemoryShortcutsRollBackConflictAndRetire()
    {
        var keys = new FakeKeys();
        bool editing = true;
        ui.EnableShortcuts(keys, () => editing);
        Assert.Empty(keys.Active);
        var turn = Start();
        ui.Begin(turn, clock.Now, default);
        var old = keys.Active["V"];
        old();
        Assert.Equal(DisplayMode.Compact, ui.Overlay.Mode);
        editing = false;
        var p = PreferenceRules.Defaults with { Source = TableSourceKind.AkagiLog, MatchFormat = "east_only" };
        ui.Commands.SavePreferences!.Execute(p);
        Assert.Throws<SettingsException>(() => ui.Commands.SavePreferences.Execute(p with { HideKey = "X" }));
        Assert.Equal(p, DesktopSettings.Load(file).ToPreferences());
        old();
        Assert.Equal(DisplayMode.Compact, ui.Overlay.Mode);
        keys.Active["V"]();
        Assert.Equal(DisplayMode.Detailed, ui.Overlay.Mode);
        ui.Commands.SavePreferences.Execute(p with { ToggleLayoutKey = "D" });
        Assert.False(keys.Active.ContainsKey("V"));
        var late = keys.Active["D"];
        clock.AdvanceTo(turn.Deadline);
        ui.Tick();
        Assert.Empty(keys.Active);
        late();
        Assert.Null(ui.Overlay.Panel);
    }

    [Fact]
    public async Task ReplaySidecarCannotEnterRowsOrLiveViews()
    {
        var t = Start();
        ui.Deliver(ui.Begin(t, clock.Now, default), Final(t));
        Flush();
        var primary = ui.Current.Turn!.Primary;
        var events = SyntheticMatch.Rows("east_only", clock).Select(r => r.Data.GetProperty("event")).ToArray();
        var index = await ui.ReviewAsync("record", "east_only", events);
        var annotation = new { match_id = "record", seq = 3L, text = "合成旁注" };
        Assert.Equal(history.Current!.Key, index!.ByTrigger[(annotation.match_id, annotation.seq)]);
        Assert.False(index.ByTrigger.ContainsKey(("record", 4L)));
        Assert.Same(primary, ui.Current.Turn!.Primary);
        Assert.DoesNotContain(annotation.text, ui.Overlay.Panel!.Summary ?? "");
        events[2] = JsonSerializer.SerializeToElement(new { type = "tsumo", annotations = new[] { annotation } });
        await Assert.ThrowsAsync<ContractException>(() => ui.ReviewAsync("record", "east_only", events));
        Assert.Same(primary, ui.Current.Turn.Primary);
        Assert.Null(ui.Current.History);
    }

    [Fact]
    public void PortRechecksActiveKeyAfterDispatch()
    {
        var t = Start();
        bool active = true;
        var port = ui.Begin(t, clock.Now, default, () => active);
        ui.Deliver(port, Final(t));
        active = false;
        Flush();
        Assert.Null(ui.Current.Position);
        Assert.Null(ui.Current.Turn);
        Assert.Null(ui.Overlay.Panel);
        active = true;
        ui.Deliver(port, Final(t));
        Assert.Null(ui.Current.Turn);
    }

    [Fact]
    public void HistoryAndTrialNeverReachOverlayComparison()
    {
        var detail = new Sink();
        ui.Overlay.ComparisonContent = detail;
        var t = Start();
        ui.Deliver(ui.Begin(t, clock.Now, default), Final(t));
        Flush();
        ui.Commands.SelectTrial!.Execute(new TrialSelection(t.Key!, t.Legal!.Actions[0]));
        var main = Desktop.Comparison.ComparisonModel.FromPublished(ui.Current, ui.Commands)!;
        var overlay = Desktop.Comparison.ComparisonModel.FromPublished(detail.Last!, ui.Commands)!;
        Assert.True(main.Trial);
        Assert.False(overlay.Trial);
        Assert.True(overlay.Focus!.Primary);
        Assert.Null(detail.Last!.History);
        ui.Commands.Hide!.Execute(null);
        Assert.Null(ui.Current.Turn);
        Assert.Null(ui.Current.Trial);
        Assert.Null(ui.Current.Position);
        Assert.Null(detail.Last.Turn);
        ui.Commands.ToggleVisibility!.Execute(null);
        Assert.Null(detail.Last.Turn);
    }
}
