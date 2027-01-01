using System.Xml.Linq;
using MahjongCodex.Desktop.MainPanel;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Desktop.Theme;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;
using GameAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.Desktop.Tests.V31.Task201;

public class Task201Tests
{
    static readonly DecisionKey Key = new(new(TableSourceKind.AkagiLog, 1), "match/hand/1");
    static readonly GameAction Cut = GameAction.FromJson("""{"id":"a","kind":"discard","tile":"0m","tsumogiri":false}""");
    static readonly GameAction Draw = GameAction.FromJson("""{"id":"b","kind":"discard","tile":"5m","tsumogiri":true}""");
    static readonly Suggestion Primary = new(Key, Cut, AdviceSource.Cloud, TimeSpan.Zero, "合成理由", ReferenceSource.BotReaction);
    static readonly DisplayTurn Turn = new(Key, TimeSpan.FromSeconds(4), new([Cut, Draw], true, []), true, Primary, Primary);
    static readonly DisplaySnapshot Live = new()
    {
        Session = Key.Session, Connected = true, Focused = true, TargetConfirmed = true, Live = true,
        Sync = SyncStatus.Synchronized, Position = Hand(), Turn = Turn, Sequence = 1
    };
    readonly PanelModel panel = new(new(new object()), new());
    readonly ManualClock clock = new();
    void Publish(DisplaySnapshot snapshot) => panel.Present(snapshot.At(clock.Now));

    static State Hand(string flags = "null,null,null,null", string first = "\"1m\"") => State.FromJson($$"""
        {"match_format":"east_only","round_wind":"E","round_number":1,"honba":0,"sticks":0,
         "self":0,"dealer":1,"scores":[25000,25000,25000,25000],"riichi":[{{flags}}],
         "hand":[{{first}},"2m","3m","4m","0m","5m","5m","6p","7p","8p","1s","2s","3s","4s"],
         "draw":"5m","discards":[[],[],[],[]],"melds":[[],[],[],[]],"dora_indicators":[]}
        """);

    [Fact]
    public void LayoutReflowsWithoutResettingDecision()
    {
        Publish(Live);
        foreach (var (width, top, stacked) in new[] { (1120,false,false), (320,true,true),
            (959,true,false), (960,false,false), (747,true,true), (748,true,false), (1120,false,false) })
        {
            panel.Resize(width);
            Assert.Equal(top, panel.TopNavigation);
            Assert.Equal(stacked, panel.Stacked);
            Assert.False(panel.Expanded);
            Assert.Equal("首选 · 打 赤五万 手切", panel.Recommendation);
        }
    }

    [Fact]
    public void TrialAndHistoryNeverReplacePrimary()
    {
        Publish(Live);
        var selection = panel.Options[1].Selection;
        Assert.Equal(new TrialSelection(Key, Draw), selection);
        var history = new HistoryKey(1, "other", 1);
        Publish(Live with { Trial = selection, SelectedHistory = history,
            History = [new(history, Key.Session.Source, Recommended: Draw)] });
        Assert.Equal(14, panel.Tiles.Count);
        Assert.Equal(2, panel.Tiles.Count(t => t.Tile?.Code == "5m"));
        Assert.Equal(TileMark.Candidate, Assert.Single(panel.Tiles, t => t.Draw).Mark);
        Assert.Equal("0m", Assert.Single(panel.Tiles, t => t.Mark == TileMark.Primary).Tile?.Code);
        Assert.Contains("五万 摸切", panel.Trial);
        Assert.Contains("赤五万 手切", panel.Recommendation);
        Assert.True(panel.Expanded);
        Publish(Live);
        Assert.False(panel.HasTrial);
        Assert.False(panel.Expanded);
        Assert.DoesNotContain(panel.Tiles, t => t.Mark == TileMark.Candidate);
    }

    [Theory]
    [InlineData("false,true,false,false", "下家")]
    [InlineData("false,false,true,false", "对家")]
    [InlineData("false,false,false,true", "上家")]
    public void WarningSurvivesOpponentTurnWithoutDiscard(string flags, string name)
    {
        var s = Live with { Position = Hand(flags) };
        Publish(s);
        Assert.True(panel.Expanded);
        panel.Expanded = false;
        Publish(s);
        Assert.False(panel.Expanded);
        Publish(s with { Turn = Turn with { IsSelfTurn = false } });
        Assert.Contains(name, panel.Warning);
        Assert.Empty(panel.Options);
        Assert.Null(panel.Reason);
        Assert.False(panel.HasComparison);
    }

    [Fact]
    public void OnlyTimelyLegalDisagreementExpands()
    {
        var other = Primary with { Source = AdviceSource.Akagi, Action = Draw };
        foreach (var suggestion in new[] { other with { Action = Cut }, other with { Key = new(Key.Session, "m/h/2") },
            other with { VerifiedAt = Turn.Deadline }, other with { Reference = null } })
        {
            Publish(Live with { Turn = Turn with { Akagi = suggestion } });
            Assert.False(panel.Expanded);
        }
        Publish(Live with { Turn = Turn with { Akagi = other } });
        Assert.True(panel.Expanded);
    }

    [Fact]
    public void NewDecisionOrNewSignalReopensDetails()
    {
        var s = Live with { Position = Hand("false,true,false,false") };
        Publish(s);
        panel.Expanded = false;
        Publish(s with { Sequence = 2 });
        Assert.False(panel.Expanded);
        var both = s with { Position = Hand("false,true,true,false") };
        Publish(both);
        Assert.True(panel.Expanded);
        panel.Expanded = false;
        Publish(both with { Turn = Turn with { Key = new(Key.Session, "match/hand/2") } });
        Assert.True(panel.Expanded);
        Assert.Null(panel.Reason);
        Publish(Live);
        Assert.False(panel.Expanded);
        Publish(Live with { Preferences = new(Layout: BaseLayout.Detailed) });
        Assert.True(panel.Expanded);
    }

    [Fact]
    public void UnknownTileIsNotReplacedAndSuppressesAdvice()
    {
        Publish(Live with { Position = Hand(first: "null") });
        AssertCleared();
        Assert.Single(panel.Tiles, t => t.Tile == null);
    }

    [Fact]
    public void ResponseWinsAndPreservesOnlyLegalOrder()
    {
        var pon = GameAction.FromJson("""{"id":"p","kind":"pon","tile":"5m","consumed":["0m","5m"],"target":1}""");
        var pass = GameAction.FromJson("""{"id":"n","kind":"pass"}""");
        var t = Turn with { IsSelfTurn = false, Legal = new([pon, pass], true, []) };
        Publish(Live with { Turn = t, Trial = new(Key, Cut) });
        Assert.True(panel.Expanded);
        Assert.Equal(["碰 五万 用 赤五万、五万（座位 1）", "过"], panel.Options.Select(o => o.Label));
        Assert.False(panel.HasTrial);
        Assert.Null(panel.Reason);
        Publish(Live with { Turn = null });
        Assert.Empty(panel.Options);
        Assert.False(panel.Expanded);
    }

    [Fact]
    public void RevocationAndDeadlineClearEveryLiveHint()
    {
        var s = Live with { Trial = new(Key, Draw) };
        foreach (var invalid in new[] { s with { Live = false }, s with { Focused = false },
            s with { Connected = false }, s with { TargetConfirmed = false }, s with { Sync = SyncStatus.Desynchronized },
            s with { Session = new(TableSourceKind.SteamVision, 2) }, s.Revoke(), new DisplaySnapshot(),
            s with { Turn = Turn with { Legal = new([Cut], false, []) } } })
        {
            Publish(s);
            Assert.True(panel.HasTrial);
            Publish(invalid);
            AssertCleared();
            if (!invalid.Ready) Assert.Empty(panel.Tiles);
        }
        clock.AdvanceTo(Turn.Deadline - TimeSpan.FromTicks(1));
        Publish(s);
        Assert.True(panel.HasTrial);
        clock.AdvanceTo(Turn.Deadline);
        Publish(s);
        AssertCleared();
    }

    void AssertCleared()
    {
        Assert.False(panel.HasTurn);
        Assert.Empty(panel.Trial);
        Assert.Empty(panel.Options);
        Assert.Empty(panel.Origin);
        Assert.Null(panel.Reason);
        Assert.All(panel.Tiles, tile => Assert.Equal(TileMark.None, tile.Mark));
    }

    [Fact]
    public void MissingFieldsDoNotBorrowCandidateFacts()
    {
        var bare = new PanelModel(new(), new());
        bare.Present(new());
        Assert.False(bare.CanConfirm || bare.CanStop || bare.CanSelect || bare.CanReset || bare.HasComparison);
        Assert.Empty(bare.Context);
        Publish(Live with { Turn = Turn with { Candidates = [new(Draw, 3, 12)] } });
        Assert.Empty(panel.Metrics);
        Assert.Empty(panel.Warning);
        Publish(Live with { Turn = Turn with { Candidates = [new(Cut, 0, 4, Risks: [new(Opponent.Upper, "现物")])] } });
        Assert.Equal("向听数 0　未见进张上限 4 张　上家 现物", panel.Metrics);
        Publish(new());
        Assert.Empty(panel.Metrics);
    }

    [Fact]
    public void MarkupWiresNavigationSlotsAndCommandsWithoutWindow()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Desktop"))) dir = dir.Parent;
        var doc = XDocument.Load(Path.Combine(dir!.FullName, "src", "Desktop", "MainPanel", "MainPanelWindow.xaml"));
        var ns = doc.Root!.Name.Namespace;
        Assert.Equal(["对局助手", "逐巡复盘", "偏好设置"], doc.Descendants(ns + "TabItem").Select(t => t.Attribute("Header")!.Value));
        Assert.Equal(["{TemplateBinding Tag}", "{Binding RelativeSource={RelativeSource TemplatedParent}, Path=Tag.Body}",
            "{Binding Slots.Comparison}", "{Binding Slots.History}", "{Binding Slots.Preferences}"],
            doc.Descendants(ns + "ContentControl").Where(t => t.Attribute("Content") != null).Select(t => t.Attribute("Content")!.Value));
        Assert.Equal(2, doc.Descendants(ns + "Button").Count(b => (string?)b.Attribute("Command") == "{Binding Commands.ConfirmTarget}"));
    }
}
