using System.Collections.Immutable;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.Desktop.Tests;

public sealed class ShellTests : IDisposable
{
    private static readonly IReadOnlyDictionary<string, FixtureCase> Cases = Fixtures.Load();
    private readonly Request request = Request.FromFixture(Cases["domain.legacy"].Input.GetRawText());
    private readonly ManualClock clock = new();
    private readonly Queue<System.Action> queue = new();
    private readonly ShellViewModel vm;

    public ShellTests()
    {
        vm = new(clock, queue.Enqueue);
        Bind(TableSourceKind.AkagiLog, 1);
    }

    public void Dispose() => vm.Dispose();
    private void Drain() { while (queue.TryDequeue(out var callback)) callback(); }
    private void Bind(TableSourceKind source, int generation)
    {
        vm.Bind(new(source, generation));
        Assert.False(vm.Focused);
        Assert.Null(vm.Panel);
        Assert.Equal(SyncStatus.Waiting, vm.Sync);
        vm.SetPresentation(true);
    }

    private TableSnapshot Snapshot(int sequence = 1, bool live = true, bool complete = true) =>
        new(vm.Session!, sequence, SyncStatus.Synchronized, live, request.State,
            [Event.FromJson("""{"match_id":"sample","hand_id":"1","actor":0,"seq":0,"kind":"draw","payload":{"tile":"9m"}}""")],
            true, request.DecisionId, new(request.Actions, complete, []), TimeSpan.FromSeconds(5));

    private Advice Result(AdviceSource source = AdviceSource.Cloud)
    {
        var key = new DecisionKey(vm.Session!, request.DecisionId);
        var origin = key.Session.Source == TableSourceKind.AkagiLog ? ReferenceSource.BotReaction : ReferenceSource.LocalWorker;
        return new(key, request.Actions[0], source, Cases["domain.legacy"].Expected.GetProperty("answer")
            .GetProperty("reason").GetString()!, TimeSpan.FromMilliseconds(250), new(key, origin, request.Akagi));
    }

    private IAdviceView Display(int sequence = 1)
    {
        var port = vm.Begin(Snapshot(sequence))!;
        port.Show(Result());
        Drain();
        Assert.NotNull(vm.Panel);
        return port;
    }

    [Theory]
    [InlineData(TableSourceKind.SteamVision, "Steam 视觉")]
    [InlineData(TableSourceKind.AkagiLog, "Akagi 日志")]
    public void DistinctOriginsAndSingleFinal(TableSourceKind source, string label)
    {
        Bind(source, 2);
        var port = Display();
        Assert.Equal(label + " · 已同步 · Codex", vm.Panel!.Attribution);
        Assert.Equal("打  九万  摸切", vm.Panel.Action);
        Assert.Contains("半庄战 · 东四局", vm.Panel.Context);
        port.Show(Result(AdviceSource.Akagi));
        Drain();
        Assert.Equal(label + " · 已同步 · Codex", vm.Panel.Attribution);
        Assert.Null(vm.Begin(Snapshot(2)));
        Assert.Null(vm.Panel);
        Bind(source, 3);
        vm.Begin(Snapshot())!.Show(Result(AdviceSource.Akagi));
        Drain();
        Assert.Equal(label + " · 已同步 · Akagi", vm.Panel!.Attribution);
    }

    [Theory]
    [InlineData("sources.pon_east_only", "东风战")]
    [InlineData("sources.pon_hanchan", "半庄战")]
    public void BothExportedTurnsRenderSameRedDiscard(string id, string format)
    {
        var sample = Cases[id].Expected;
        foreach (var source in Enum.GetValues<TableSourceKind>())
        {
            Bind(source, 2 + (int)source);
            // Direct and log adapters present the same normalized web snapshot.
            var data = sample.GetProperty(source == TableSourceKind.AkagiDirect ? "AkagiLog" : source.ToString());
            var actions = data.GetProperty("actions").EnumerateArray()
                .Select(a => Domain.Action.FromJson(a.GetRawText())).ToImmutableArray();
            var snapshot = new TableSnapshot(vm.Session!, 1, SyncStatus.Synchronized, true,
                State.FromJson(data.GetProperty("state").GetRawText()), decisionId: "demo/1/1",
                legal: new(actions, true, []), deadline: TimeSpan.FromSeconds(5));
            vm.Begin(snapshot)!.Show(new(snapshot.Key!, actions[0], AdviceSource.Offline, "合成展示", TimeSpan.Zero));
            Drain();
            Assert.StartsWith(format, vm.Panel!.Context);
            Assert.Equal("打  赤五万  手切", vm.Panel.Action);
            Assert.EndsWith(" · 本地", vm.Panel.Attribution);
            ParityAssert.Equal(id, sample.GetProperty("AkagiLog").GetProperty("actions")[0], actions[0].Json);
        }
    }

    private void NextDecision(int sequence)
    {
        var snapshot = new TableSnapshot(vm.Session!, sequence, SyncStatus.Synchronized, true, request.State,
            decisionId: "sample/1/9", legal: new(request.Actions, true, []), deadline: TimeSpan.FromSeconds(5));
        vm.Begin(snapshot)!.Show(new(snapshot.Key!, request.Actions[0], AdviceSource.Offline, "下一巡", TimeSpan.Zero));
        Drain();
        Assert.Equal("下一巡", vm.Panel!.Reason);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public void FocusPauseHideInvalidate(bool focused, bool paused, bool hidden)
    {
        var port = Display();
        port.Show(Result());
        vm.SetPresentation(focused, paused, hidden);
        Assert.Null(vm.Panel);
        Assert.Null(vm.Begin(Snapshot(2)));
        vm.SetPresentation(true);
        Drain();
        Assert.Null(vm.Panel);
        Assert.Null(vm.Begin(Snapshot(2)));
        Assert.Null(vm.Begin(Snapshot(3)));
        NextDecision(4);
    }

    [Xunit.Fact]
    public void ReorderedSameKeyAndStaleClear()
    {
        var stale = vm.Begin(Snapshot())!;
        stale.Show(Result());
        var active = vm.Begin(Snapshot(2))!;
        Drain();
        Assert.Null(vm.Panel);
        active.Show(Result());
        stale.Clear();
        Drain();
        Assert.Null(vm.Begin(Snapshot()));
        Assert.NotNull(vm.Panel);
        active.Clear();
        Drain();
        Assert.Null(vm.Panel);
    }

    [Xunit.Fact]
    public void SwitchingAndResyncRejectSameId()
    {
        var old = Snapshot();
        var answer = Result();
        Display().Show(answer);
        Bind(TableSourceKind.SteamVision, 2);
        Assert.Null(vm.Begin(old));
        vm.Begin(Snapshot())!.Show(answer);
        Drain();
        Assert.Null(vm.Panel);
        var steam = Result();
        Bind(TableSourceKind.AkagiLog, 3);
        var port = vm.Begin(Snapshot())!;
        port.Show(answer);
        port.Show(steam);
        Drain();
        Assert.Null(vm.Panel);
        Assert.Throws<ArgumentException>(() => vm.Bind(old.Session));
        Display(2);
        Assert.Null(vm.Begin(new(vm.Session!, 3, SyncStatus.Desynchronized, false)));
        Assert.Equal("Akagi 日志 · 失同步", vm.Status);
        Assert.Null(vm.Panel);
        Assert.Null(vm.Begin(Snapshot(4, live: false)));
        Assert.Null(vm.Begin(Snapshot(5, complete: false)));
        NextDecision(6);
        vm.Begin(new(vm.Session!, 7, SyncStatus.Synchronized, true));
        Assert.Null(vm.Panel);
    }

    [Xunit.Fact]
    public void InvalidProvenanceOrActionCannotWin()
    {
        var port = vm.Begin(Snapshot())!;
        var a = Result();
        port.Show(a with { Key = new(vm.Session!, "sample/1/9") });
        port.Show(a with { Reference = null });
        port.Show(a with { Reference = a.Reference! with { Source = ReferenceSource.LocalWorker } });
        port.Show(a with { Source = AdviceSource.Akagi, Action = request.Actions[1] });
        port.Show(a with { Action = Domain.Action.FromJson("""{"id":"a","kind":"pass"}""") });
        Drain();
        Assert.Null(vm.Panel);
        port.Show(a);
        Drain();
        Assert.NotNull(vm.Panel);
    }

    [Xunit.Fact]
    public void ExactDeadlineAndQueueDelay()
    {
        clock.AdvanceTo(TimeSpan.FromMilliseconds(4999));
        Display();
        clock.AdvanceBy(TimeSpan.FromMilliseconds(1));
        vm.Expire();
        Assert.Null(vm.Panel);
        Assert.False(vm.HasTurn);
        Assert.Null(vm.Begin(Snapshot(2)));
    }

    [Xunit.Fact]
    public void QueuedBeforeDeadlineDeliveredAfter()
    {
        vm.Begin(Snapshot())!.Show(Result());
        clock.AdvanceTo(TimeSpan.FromSeconds(5));
        Drain();
        Assert.Null(vm.Panel);
    }

    [Xunit.Fact]
    public void CancellationAndExitReleaseOnce()
    {
        using var cancellation = new CancellationTokenSource();
        vm.Begin(Snapshot(), cancellation.Token)!.Show(Result());
        cancellation.Cancel();
        Drain();
        Assert.Null(vm.Panel);
        var port = Display(2);
        int exits = 0;
        using var registration = vm.Lifetime.Register(() => exits++);
        var late = Result();
        port.Show(late);
        vm.Dispose();
        vm.Dispose();
        Drain();
        port.Show(late);
        Assert.Empty(queue);
        Assert.Equal(1, exits);
        Assert.True(vm.Closed);
        Assert.False(vm.HasTurn);
        Assert.Null(vm.Session);
        Assert.Null(vm.Panel);
        Assert.Empty(queue);
        Assert.Throws<ObjectDisposedException>(() => vm.Bind(late.Key.Session));
    }
}
