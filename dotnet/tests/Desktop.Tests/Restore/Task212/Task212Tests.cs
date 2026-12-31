using MahjongCodex.Desktop.Overlay;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;
using GameAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.Desktop.Tests.Restore.Task212;

public class Task212Tests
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
    public Task212Tests() => view = new(new(), clock);

    private static State Position(string flags = "null,null,null,null") => State.FromJson($$"""
        {"match_format":"east_only","round_wind":"E","round_number":1,"honba":0,"sticks":0,
         "self":0,"dealer":1,"scores":[25000,25000,25000,25000],"riichi":[{{flags}}],
         "hand":["1m","2m","3m","4m","0m","5m","6p","7p","8p","1s","2s","3s","4s","5s"],
         "draw":"5s","discards":[[],[],[],[]],"melds":[[],[],[],[]],"dora_indicators":[]}
        """);

    private static readonly DemoStatus Demo = new("合成场", "南二局", 4, null, null, false, "self");
    private static readonly DisplaySnapshot Frame = Live with
    {
        Demo = Demo, Trial = new(Key, Five),
        Turn = Turn with { Candidates = [
            new(Red, 0, 3, [new(new("2s"), 3)], [new(Opponent.Across, "中危")], "2600", "保二"),
            new(Five, 1, 7, Risks: [new(Opponent.Upper, "低危")])] }
    };

    [Fact]
    public void CompactIsIndependentOfTrialAndDetailsExcludePrimary()
    {
        view.Present(Frame);
        Assert.Equal(DisplayMode.Compact, view.Mode);
        var p = view.Panel!;
        Assert.Equal("南二局 · 第 4 巡　/ 模拟", p.Caption);
        Assert.Equal("打出 赤五万", p.ActionLabel);
        Assert.Contains("模拟", p.Attribution);
        Assert.Equal(["未知", "中危", "未知"], p.Three.Select(r => r.Text));
        Assert.Empty(p.Alternatives);
        view.ToggleLayout();
        p = view.Panel!;
        Assert.Equal("保二 · 2600", p.Goal);
        Assert.Equal("×3", Assert.Single(p.Outs).Count);
        Assert.Equal("低危", Assert.Single(p.Alternatives).Risk.Text);
        Assert.Equal("5m", p.Alternatives[0].Tile!.Code);
        view.Present(Frame);
        Assert.Equal(DisplayMode.Detailed, view.Mode);
    }

    [Fact]
    public void OnlyValidDisagreementOrRiichiExpands()
    {
        view.Present(Frame with { Turn = Turn with { Akagi = Bot with { Key = new(Key.Session, "old") } } });
        Assert.Null(view.Panel!.Split);
        Assert.Equal(DisplayMode.Compact, view.Mode);
        view.Present(Frame with { Turn = Turn with { Akagi = Bot, ChoiceReason = "选择" } });
        Assert.Equal(DisplayMode.Detailed, view.Mode);
        Assert.Contains("Akagi", view.Panel!.Split);
        Assert.Contains("Codex", view.Panel.Split);
        Assert.Contains("选择", view.Panel.Explanation);
        view.ToggleLayout();
        view.Present(Frame with { Position = Position("false,false,false,true") });
        Assert.Equal(DisplayMode.Detailed, view.Mode);
        Assert.Equal("上家立直", view.Panel!.Alert);
    }

    [Fact]
    public void SeekAndOtherRemoveAllOldBodyContent()
    {
        view.Present(Frame);
        view.ToggleLayout();
        view.Present(Frame with { Demo = Demo with { Mode = "other" } });
        Assert.Equal(DisplayMode.Status, view.Mode);
        Assert.Contains("对手回合", view.Panel!.Caption);
        Assert.Null(view.Panel.Tile);
        Assert.Empty(view.Panel.Three);
        Assert.Empty(view.Panel.Alternatives);
        view.Present(Frame with { Sequence = 1, Demo = Demo with { MatchTitle = "另一场" } });
        Assert.Equal(DisplayMode.Compact, view.Mode);
        view.Hide();
        Assert.Null(view.Panel);
        view.ToggleVisibility();
        Assert.Null(view.Panel!.Primary);
        view.Present(Frame);
        Assert.Equal(DisplayMode.Compact, view.Mode);
    }

    [Fact]
    public void ResponseEvenWhenPassingShowsOfferedTile()
    {
        var pass = GameAction.FromJson("""{"id":"p","kind":"pass"}""");
        var pon = GameAction.FromJson("""{"id":"m","kind":"pon","tile":"5m","consumed":["0m","5m"],"target":3}""");
        view.Present(Frame with { Demo = Demo with { Mode = "call" }, Turn =
            new(Key, Turn.Deadline, new([pon, pass], true, []), false, Cloud with { Action = pass }) });
        view.ToggleLayout();
        Assert.Equal(DisplayMode.Detailed, view.Mode);
        Assert.Equal("上家打出五万 · 建议过", view.Panel!.ActionLabel);
        Assert.Equal("5m", view.Panel.Tile!.Code);
        Assert.Empty(view.Panel.Three);
        Assert.Contains("鸣牌示例", view.Panel.Caption);
    }

    [Fact]
    public void ExpiryClosesAndRevocationDoesNotReopenAdvice()
    {
        view.Present(Live);
        Assert.DoesNotContain("模拟", view.Panel!.Caption);
        clock.AdvanceTo(Turn.Deadline);
        view.Tick();
        Assert.True(view.Expired);
        Assert.Null(view.Panel!.Primary);
        view.Present(Live with { Turn = Turn with { Deadline = TimeSpan.FromMinutes(1) } });
        Assert.True(view.Expired);
        view.Present(Live with { Focused = false });
        Assert.Null(view.Panel);
    }

    [Fact]
    public void SwitchingSourcesCannotLeaveDemoOrRestoreOldLiveGeneration()
    {
        view.Present(Live);
        view.Present(Frame);
        Assert.True(view.IsDemo);
        view.Present(Live);
        Assert.False(view.IsDemo);
        Assert.Null(view.Panel);
        view.Present(Frame with { Demo = Demo with { Mode = "call" } });
        Assert.Null(view.Panel!.Primary);
        Assert.Empty(view.Panel.Three);
    }

    [Fact]
    public void WindowUsesLocalRowsAndStartsNonActivating()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        const string path = "src/Desktop/OverlayWindow.xaml";
        while (root != null && !File.Exists(Path.Combine(root.FullName, path))) root = root.Parent;
        var window = System.Xml.Linq.XDocument.Load(Path.Combine(root!.FullName, path)).Root!;
        Assert.Equal("Window", window.Name.LocalName);
        foreach (var name in new[] { "ShowActivated", "ShowInTaskbar", "Focusable", "IsHitTestVisible" })
            Assert.Equal("False", window.Attribute(name)?.Value);
        Assert.Equal("True", window.Attribute("Topmost")?.Value);
        Assert.Contains("{Binding Alternatives}", window.ToString());
        Assert.DoesNotContain("ComparisonContent", window.ToString());
    }

    [Theory]
    [InlineData(0, 1920, 0, 1440, 1482)]
    [InlineData(-1920, 0, -1440, 0, -1882)]
    [InlineData(0, 1440, 0, 1440, 1012)]
    public void FreePositionPrefersUnusedSide(int start, int end, int left, int right, int expected)
        => Assert.Equal(expected, OverlayBounds.Side(start, end, 400, left, right, 120));
}
