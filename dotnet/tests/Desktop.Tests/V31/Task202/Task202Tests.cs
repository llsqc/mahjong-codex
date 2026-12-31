using MahjongCodex.Desktop.Overlay;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;
using GameAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.Desktop.Tests.V31.Task202;

public class Task202Tests
{
    private static readonly DecisionKey Key = new(new(TableSourceKind.AkagiLog, 1), "demo/1/2");
    private static readonly GameAction Red = GameAction.FromJson("""{"id":"a","kind":"discard","tile":"0m","tsumogiri":false}""");
    private static readonly GameAction Five = GameAction.FromJson("""{"id":"b","kind":"discard","tile":"5m","tsumogiri":false}""");
    private static readonly Suggestion Cloud = new(Key, Red, AdviceSource.Cloud, TimeSpan.Zero, "理由", ReferenceSource.BotReaction);
    private static readonly Suggestion Bot = new(Key, Five, AdviceSource.Akagi, TimeSpan.Zero, Reference: ReferenceSource.BotReaction);
    private static readonly DisplayTurn Turn = new(Key, TimeSpan.FromSeconds(5), new([Red, Five], true, []), true, Cloud, Cloud);
    private static readonly DisplaySnapshot Live = new()
    {
        Session = Key.Session, Sequence = 2, Live = true, Focused = true, Connected = true,
        TargetConfirmed = true, Sync = SyncStatus.Synchronized, Position = Position(), Turn = Turn
    };
    private readonly ManualClock clock = new();
    private readonly OverlayPresenter view;
    public Task202Tests() => view = new(new(), clock);

    private static State Position(string flags = "null,null,null,null") => State.FromJson($$"""
        {"match_format":"east_only","round_wind":"E","round_number":1,"honba":0,"sticks":0,
         "self":0,"dealer":1,"scores":[25000,25000,25000,25000],"riichi":[{{flags}}],
         "hand":["1m","2m","3m","4m","0m","5m","6p","7p","8p","1s","2s","3s","4s","5s"],
         "draw":"5s","discards":[[],[],[],[]],"melds":[[],[],[],[]],"dora_indicators":[]}
        """);

    [Fact]
    public void ConcurrentSignalsOnlyExpandOnceAndNewSeatReopens()
    {
        view.Present(Live);
        Assert.Equal(DisplayMode.Compact, view.Mode);
        int expansions = 0;
        view.ModeChanged += (_, _) => { if (view.Mode == DisplayMode.Detailed) expansions++; };
        var both = Live with { Position = Position("null,true,null,null"), Turn = Turn with { Akagi = Bot } };
        view.Present(both);
        view.Present(both);
        Assert.Equal(1, expansions);
        Assert.Contains("下家立直", view.Panel!.Header);
        Assert.Contains("分歧", view.Panel.Header);
        view.ToggleLayout();
        view.Present(both);
        Assert.Equal(DisplayMode.Compact, view.Mode);
        view.Present(both with { Position = Position("null,true,true,null") });
        Assert.Equal(2, expansions);
        view.ToggleLayout();
        view.Present(both with { Sequence = 3, Turn = Turn with { Key = Key with { DecisionId = "demo/1/3" } } });
        Assert.Equal(DisplayMode.Detailed, view.Mode);
    }

    [Fact]
    public void OnlyValidNewDisagreementUnlocksManualLayout()
    {
        var alert = Live with { Position = Position("null,null,null,true") };
        view.Present(alert);
        view.ToggleLayout();
        foreach (var bad in new[] { Bot with { VerifiedAt = TimeSpan.FromMilliseconds(1) },
            Bot with { Reference = null }, Bot with { Action = Red },
            Bot with { Key = Key with { DecisionId = "demo/1/1" } },
            Bot with { Action = GameAction.FromJson("""{"id":"b","kind":"pass"}""") } })
        {
            view.Present(alert with { Turn = Turn with { Akagi = bad } });
            Assert.Equal(DisplayMode.Compact, view.Mode);
        }
        view.Present(alert with { Turn = Turn with { Akagi = Bot } });
        Assert.Equal(DisplayMode.Detailed, view.Mode);
        view.Present(Live);
        Assert.Equal(DisplayMode.Compact, view.Mode);
    }

    [Fact]
    public void OtherSeatCanOfferOnlyVerifiedResponses()
    {
        var pass = GameAction.FromJson("""{"id":"p","kind":"pass"}""");
        var pon = GameAction.FromJson("""{"id":"m","kind":"pon","tile":"5m","consumed":["0m","5m"],"target":3}""");
        var response = new DisplayTurn(Key, Turn.Deadline, new([pon, pass], true, []), false);
        view.Present(Live with { Turn = response });
        view.ToggleLayout();
        Assert.Equal(DisplayMode.Detailed, view.Mode);
        Assert.Contains("碰", view.Panel!.Options);
        Assert.Contains("过", view.Panel.Options);
        Assert.Contains("赤五万", view.Panel.Options);
        Assert.DoesNotContain("吃", view.Panel.Options);
        view.Present(Live with { Turn = null });
        Assert.Equal(DisplayMode.Status, view.Mode);
        Assert.Null(view.Panel!.Options);
        view.Present(Live with { Turn = response });
        Assert.Equal(DisplayMode.Status, view.Mode);
    }

    [Fact]
    public void NoDecisionShowsOnlyStatus()
    {
        foreach (var item in new[] { Live with { Turn = Turn with { IsSelfTurn = false } },
            Live with { Turn = Turn with { Legal = new([Red], false, []) } }, Live with { Position = null } })
        {
            view.Present(item);
            Assert.Equal(DisplayMode.Status, view.Mode);
            Assert.Null(view.Panel!.Primary);
        }
    }

    [Fact]
    public void DeadlineCannotBeRenewedByLayoutOrRepublish()
    {
        view.Present(Live);
        clock.AdvanceTo(TimeSpan.FromMilliseconds(4999));
        view.ToggleLayout();
        view.Present(Live with { Turn = Turn with { Deadline = TimeSpan.FromSeconds(9) } });
        Assert.Equal(TimeSpan.FromMilliseconds(1), view.Remaining);
        clock.AdvanceTo(Turn.Deadline);
        view.Tick();
        Assert.Equal(TimeSpan.Zero, view.Remaining);
        Assert.Null(view.Panel!.Primary);
        view.Present(Live with { Sequence = 3, Turn = Turn with { Deadline = TimeSpan.FromSeconds(9) } });
        Assert.Equal(DisplayMode.Status, view.Mode);
    }

    [Fact]
    public void HidePersistsUntilExplicitShowAndNeverReplays()
    {
        view.Present(Live);
        view.Hide();
        view.ToggleLayout();
        view.Present(Live);
        Assert.Null(view.Panel);
        Assert.Equal(DisplayMode.Hidden, view.Mode);
        view.ToggleVisibility();
        view.Present(Live);
        Assert.Equal(DisplayMode.Status, view.Mode);
        view.ToggleVisibility();
        Assert.Null(view.Panel);
    }

    [Fact]
    public void InvalidationsAndOldCallbacksCannotReopen()
    {
        foreach (var invalid in new[] { Live with { Live = false }, Live with { Connected = false },
            Live with { Focused = false }, Live with { TargetConfirmed = false },
            Live with { Sync = SyncStatus.Desynchronized }, new DisplaySnapshot() })
        {
            var sink = new OverlayPresenter(new(), clock);
            sink.Present(Live);
            sink.Present(invalid);
            Assert.Null(sink.Panel);
            sink.Present(Live);
            Assert.Null(sink.Panel?.Primary);
        }
    }

    [Fact]
    public void SourceAndSequenceFenceProtectNewTurn()
    {
        view.Present(Live);
        var next = new TableSession(TableSourceKind.SteamVision, 1);
        view.Present(Live with { Session = next, Sequence = 1, Turn = null });
        view.Present(Live);
        Assert.Equal(DisplayMode.Status, view.Mode);
        var key = new DecisionKey(next, Key.DecisionId);
        view.Present(Live with { Session = next, Turn = Turn with { Key = key, Primary = Cloud with
            { Key = key, Reference = ReferenceSource.LocalWorker } } });
        view.Present(Live with { Session = next, Sequence = 1, Connected = false });
        view.Present(Live);
        Assert.Contains("Steam", view.Panel!.Header);
        Assert.Contains("赤五万", view.Panel.Primary);
    }

    private sealed class Collector : IDisplaySink
    {
        public DisplaySnapshot? Latest { get; private set; }
        public void Present(DisplaySnapshot snapshot) => Latest = snapshot;
    }

    [Fact]
    public void TrialDoesNotChangePrimaryAndDetailIsCleared()
    {
        var comparison = new Collector();
        view.ComparisonContent = comparison;
        view.Present(Live with { Preferences = new(Layout: BaseLayout.Detailed, Opacity: .8),
            Trial = new(Key, Five), Turn = Turn with { ChoiceReason = "攻守", Candidates = [
                new(Red, 1, 9, [new(new("5p"), 2)], [new(Opponent.Upper, "低", true, "现物")], "3900", "保二"),
                new(Five)] } });
        Assert.Equal(.8, view.Opacity);
        Assert.Null(comparison.Latest!.Trial);
        Assert.Same(Red, comparison.Latest.Turn!.Primary!.Action);
        var panel = view.Panel!;
        Assert.Equal("0m", panel.Tile!.Code);
        Assert.Contains("Codex", panel.Primary);
        Assert.Contains("1 向听", panel.Summary);
        Assert.Contains("9 张", panel.Summary);
        Assert.Contains("上家 立直", panel.Risks);
        Assert.Contains("现物", panel.Risks);
        Assert.Contains("对家 未知", panel.Risks);
        Assert.Contains("下家 未知", panel.Risks);
        Assert.Contains("攻守", panel.Comparison);
        Assert.DoesNotContain("Akagi", panel.Comparison);
        Assert.Contains("五筒×2", panel.Candidates![0]);
        Assert.Contains("3900", panel.Candidates[0]);
        Assert.Contains("保二", panel.Candidates[0]);
        view.Hide();
        Assert.Null(comparison.Latest.Turn);
    }

    [Fact]
    public void RetiredTurnDoesNotMaskDisconnectOrReplaceNewDecision()
    {
        view.Present(Live);
        view.Present(Live.Revoke());
        view.Present(Live with { Connected = false });
        Assert.Equal(DisplayMode.Hidden, view.Mode);
        var key = Key with { DecisionId = "demo/1/3" };
        view.Present(Live with { Sequence = 3, Turn = Turn with { Key = key, Primary = Cloud with { Key = key } } });
        view.Present(Live with { Sequence = 3, Turn = Turn with { Akagi = Bot } });
        Assert.Equal(DisplayMode.Compact, view.Mode);
        Assert.NotNull(view.Panel!.Primary);
    }

    [Fact]
    public void QueuedLegacyAdviceIsDroppedAfterHide()
    {
        var queue = new Queue<System.Action>();
        using var model = new ShellViewModel(clock, queue.Enqueue);
        model.Bind(Key.Session);
        model.SetPresentation(true);
        var port = model.Begin(new(Key.Session, 2, SyncStatus.Synchronized, true, Live.Position,
            [], false, Key.DecisionId, Turn.Legal, Turn.Deadline));
        Assert.NotNull(port);
        port.Show(new(Key, Red, AdviceSource.Offline, "ok", TimeSpan.Zero));
        model.SetPresentation(true, hidden: true);
        model.SetPresentation(true);
        Assert.Single(queue)();
        Assert.Null(model.Panel);
        Assert.False(model.HasTurn);
    }

    [Fact]
    public void WindowMarkupDefaultsToNonActivatingAndNonInteractive()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src/Desktop/OverlayWindow.xaml")))
            dir = dir.Parent;
        var root = System.Xml.Linq.XDocument.Load(Path.Combine(dir!.FullName, "src/Desktop/OverlayWindow.xaml")).Root!;
        foreach (var property in new[] { "ShowActivated", "Focusable", "IsHitTestVisible", "ShowInTaskbar" })
            Assert.Equal("False", root.Attribute(property)?.Value);
    }

    [Theory]
    [InlineData(-1920, 16, 144, 600, -1920, 0, -1896)]
    [InlineData(-50, 16, 192, 780, -1920, 0, -780)]
    [InlineData(0, -100, 96, 390, 0, 320, 0)]
    [InlineData(int.MaxValue, 16, 192, 200, 0, 1080, 880)]
    public void ClampToWorkArea(int origin, double offset, int dpi, int size, int start, int end, int expected) =>
        Assert.Equal(expected, OverlayBounds.Coordinate(origin, offset, dpi, size, start, end));
}
