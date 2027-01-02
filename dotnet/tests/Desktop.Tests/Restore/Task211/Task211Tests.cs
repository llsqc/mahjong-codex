using System.Xml.Linq;
using MahjongCodex.Desktop.MainPanel;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Desktop.Theme;
using MahjongCodex.Domain;
using Xunit;
using GameAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.Desktop.Tests.Restore.Task211;

public class Task211Tests
{
    private readonly PanelModel panel = new(new(new object()), new());

    private static DisplaySnapshot Example()
    {
        DecisionKey key = new(new(TableSourceKind.AkagiLog, 1), "synthetic");
        var cut = GameAction.FromJson("""{"id":"one","kind":"discard","tile":"2p","tsumogiri":true}""");
        var keep = GameAction.FromJson("""{"id":"two","kind":"discard","tile":"2p","tsumogiri":false}""");
        var hand = State.FromJson("""
            {"match_format":"hanchan","round_wind":"S","round_number":2,"honba":1,"sticks":0,
             "self":0,"dealer":1,"scores":[26100,29000,20200,24700],
             "hand":["2p","1m","2m","3m","4m","5m","6m","7p","8p","9p","1s","2s","3s","2p"],
             "draw":"2p","discards":[[],[],[],[]],"melds":[[],[],[],[]],"dora_indicators":[]}
            """);
        return new DisplaySnapshot
        {
            Session = key.Session, Connected = true, Live = true, Focused = true, TargetConfirmed = true,
            Position = hand, Sync = SyncStatus.Synchronized,
            Turn = new(key, TimeSpan.FromSeconds(3), new([cut, keep], true, []), true,
                new(key, cut, AdviceSource.Offline, TimeSpan.Zero, "模拟"), Candidates: [new(keep, PointsRange: "其他")]),
            Demo = new("合成", "南二局", 8, null, null, false, "self"), Trial = new(key, keep)
        }.At(TimeSpan.Zero);
    }

    [Fact]
    public void HomeUsesOnlyCurrentFactsAndSeparatesDuplicateDraw()
    {
        panel.Present(Example());
        Assert.True(panel.ShowBoard && panel.ShowMatrix && panel.Self);
        Assert.False(panel.ShowConnection);
        Assert.Equal("北", panel.Wind);
        Assert.Equal("南二局", panel.Round);
        Assert.Equal("26,100", panel.Score);
        Assert.Equal("暂列第2，距上一名还差2,900点", panel.Placement);
        Assert.True(panel.HasTrial);
        Assert.Empty(panel.Points);
        Assert.Equal(TileMark.Primary, panel.Tiles[^1].Mark);
        Assert.Equal(TileMark.Candidate, panel.Tiles[0].Mark);
        Assert.Equal("one", panel.TileSelection(panel.Tiles[^1])!.Action.Id);
        Assert.Equal("two", panel.TileSelection(panel.Tiles[0])!.Action.Id);
    }

    [Theory]
    [InlineData("other")]
    [InlineData("call")]
    public void ChangingModeRemovesSelfAdvice(string mode)
    {
        var s = Example();
        panel.Present(s);
        panel.Present(s with { Demo = s.Demo! with { Mode = mode, Playing = true } });
        Assert.False(panel.ShowMatrix || panel.HasTrial || panel.ShowDecision);
        Assert.Equal(mode == "other", panel.ShowBoard);
        Assert.Contains("暂停", panel.PlayLabel);
        Assert.Empty(panel.Options);
        Assert.All(panel.Tiles, t => Assert.Equal(TileMark.None, t.Mark));
        panel.Present(s with { Connected = false });
        Assert.Empty(panel.Tiles);
        Assert.False(panel.ShowBoard);
    }

    [Fact]
    public void ResponseExpiresWithoutLeakingTrialOrSelfAdvice()
    {
        var s = Example();
        var pass = GameAction.FromJson("""{"id":"pass","kind":"pass"}""");
        var pon = GameAction.FromJson("""{"id":"pon","kind":"pon","tile":"2p","consumed":["2p","2p"],"target":1}""");
        var call = s with
        {
            Demo = s.Demo! with { Mode = "call" },
            Turn = s.Turn! with
            {
                IsSelfTurn = false, Legal = new([pon, pass], true, []),
                Primary = new(s.Turn.Key, pass, AdviceSource.Offline, TimeSpan.Zero, "模拟过")
            }
        };
        panel.Present(call.At(TimeSpan.Zero));
        Assert.True(panel.ShowCallOptions);
        Assert.Equal("2p", panel.OfferedTile?.Tile?.Code);
        Assert.False(panel.HasTrial || panel.ShowBoard);
        Assert.Contains("过", panel.CallAdvice);
        Assert.Equal(2, panel.Options.Count);
        panel.Present(call.At(call.Turn.Deadline));
        Assert.False(panel.ShowCallOptions);
        Assert.Null(panel.OfferedTile);
        Assert.Empty(panel.Options);
        Assert.Null(panel.Reason);
    }

    [Theory]
    [InlineData(1440, 1140, 234)]
    [InlineData(1120, 1042, 226)]
    [InlineData(820, 763, 204)]
    public void WidthUsesLogicalPixels(int width, int page, int table)
    {
        panel.Resize(width);
        Assert.Equal(page, Math.Round(panel.PageWidth));
        Assert.Equal(table, Math.Round(panel.TableHeight));
        Assert.Equal(width <= 820, panel.Narrow);
    }

    [Fact]
    public void HomeIsFirstWithSharedPlaybackAndOneComparison()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Desktop"))) dir = dir.Parent;
        var doc = XDocument.Load(Path.Combine(dir!.FullName, "src", "Desktop", "MainPanel", "MainPanelWindow.xaml"));
        var ns = doc.Root!.Name.Namespace;
        Assert.Equal(["对局助手", "逐巡复盘", "偏好设置"], doc.Descendants(ns + "TabItem").Select(t => t.Attribute("Header")!.Value));
        Assert.Single(doc.Descendants(ns + "Binding"), t => (string?)t.Attribute("Path") == "Slots.Playback");
        Assert.Single(doc.Descendants(ns + "ContentControl"), t => (string?)t.Attribute("Content") == "{Binding Slots.Comparison}");
        var commands = doc.Descendants(ns + "Button").Where(b => (string?)b.Attribute("Command") == "{Binding Commands.DemoCommand}");
        foreach (var name in new[] { "self", "other", "call", "play", "overlay", "next" })
            Assert.Contains(commands, b => (string?)b.Attribute("CommandParameter") == name);
    }
}
