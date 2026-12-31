using MahjongCodex.App.Runtime.Contracts;
using MahjongCodex.App.Runtime.Modes;
using MahjongCodex.App.Runtime.Presentation;
using MahjongCodex.Desktop.History;
using MahjongCodex.Desktop.MainPanel;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;
using MoveAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.App.Tests.Task225;

public sealed class DisplayTests
{
    private readonly ManualClock clock = new();
    private readonly SyntheticDisplay display;
    private readonly PanelModel panel = new(new(Playback: new object()), new());
    private readonly HistoryViewModel review = new(new());
    private static readonly DecisionKey Key = new(new(TableSourceKind.AkagiLog, 1), "web-1/1/2");
    private static readonly MoveAction Red = MoveAction.FromJson("""{"id":"a","kind":"discard","tile":"0m","tsumogiri":false}""");
    private static readonly MoveAction Five = MoveAction.FromJson("""{"id":"b","kind":"discard","tile":"5m","tsumogiri":false}""");
    private static readonly Suggestion Cloud = new(Key, Red, AdviceSource.Cloud, TimeSpan.Zero, "合成", ReferenceSource.BotReaction);
    private static readonly Suggestion Bot = new(Key, Five, AdviceSource.Akagi, TimeSpan.Zero, Reference: ReferenceSource.BotReaction);
    private static readonly DisplayTurn Turn = new(Key, TimeSpan.FromSeconds(5), new([Red, Five], true, []), true, Cloud, Cloud);
    internal static readonly DisplaySnapshot Live = new()
    {
        Session = Key.Session, Sequence = 2, Live = true, Focused = true, Connected = true,
        TargetConfirmed = true, Sync = SyncStatus.Synchronized, Position = Position(), Turn = Turn
    };

    internal static State Position(string flags = "null,null,null,null") => State.FromJson($$"""
        {"match_format":"east_only","round_wind":"E","round_number":1,"honba":0,"sticks":0,
         "self":0,"dealer":1,"scores":[25000,25000,25000,25000],"riichi":[{{flags}}],
         "hand":["1m","2m","3m","4m","0m","5m","6p","7p","8p","1s","2s","3s","4s","5s"],
         "draw":"5s","discards":[[],[],[],[]],"melds":[[],[],[],[]],"dora_indicators":[]}
        """);

    public DisplayTests()
    {
        display = new(clock);
        display.Changed += panel.Present;
        display.Changed += review.Present;
        display.Select();
    }

    [Fact]
    public void KeysAndExpiry()
    {
        display.Present(Live);
        Assert.Equal("合成联调", panel.Badge);
        Assert.Equal(DisplayMode.Compact, display.Overlay.Mode);
        Assert.Contains("模拟", display.Overlay.Panel!.Caption);
        Assert.True(display.Shortcut("V"));
        Assert.Equal(DisplayMode.Detailed, display.Overlay.Mode);
        Assert.True(display.Shortcut("Esc"));
        Assert.Null(display.Overlay.Panel);
        display.Shortcut("V");
        Assert.Null(display.Overlay.Panel?.Primary);
        display.Present(Live with { Turn = Turn with { Deadline = TimeSpan.FromSeconds(8) } });
        clock.AdvanceTo(Turn.Deadline);
        display.Tick();
        Assert.False(panel.HasPosition);
        Assert.Null(display.Overlay.Panel);
        display.Present(Live with { Turn = Turn with { Deadline = TimeSpan.FromSeconds(8) } });
        Assert.False(panel.HasTurn);
    }

    [Fact]
    public void DisagreementRequiresSameDecision()
    {
        display.Present(Live with { Turn = Turn with { Akagi = Bot with { Key = Key with { DecisionId = "old" } } } });
        Assert.False(panel.Expanded);
        Assert.Equal(DisplayMode.Compact, display.Overlay.Mode);
        display.Present(Live with { Turn = Turn with { Akagi = Bot } });
        Assert.True(panel.Expanded);
        Assert.Contains("分歧", display.Overlay.Panel!.Split);
        Assert.Equal(DisplayMode.Detailed, display.Overlay.Mode);
    }

    [Fact]
    public void RiichiThenOtherTurn()
    {
        display.Present(Live with { Position = Position("null,true,null,null") });
        Assert.Equal(DisplayMode.Detailed, display.Overlay.Mode);
        Assert.Contains("下家立直", panel.Warning);
        display.Present(Live with { Sequence = 3, Turn = null });
        Assert.Equal(DisplayMode.Status, display.Overlay.Mode);
        Assert.Null(display.Overlay.Panel!.Primary);
        Assert.False(panel.HasTurn);
        display.Present(Live);
        Assert.False(panel.HasTurn);
    }

    [Fact]
    public void OnlyLegalResponses()
    {
        display.Present(Call());
        display.Shortcut("V");
        Assert.Equal(DisplayMode.Detailed, display.Overlay.Mode);
        Assert.Contains("赤五万", display.Overlay.Panel!.Options);
        Assert.DoesNotContain("吃", display.Overlay.Panel.Options);
        Assert.Null(display.Current.Turn!.Primary);
        Assert.Equal(2, panel.Options.Count);
        Assert.Equal("未记录", review.Current!.Detail.Recommendation);
    }

    internal static DisplaySnapshot Call()
    {
        var pass = MoveAction.FromJson("""{"id":"p","kind":"pass"}""");
        var pon = MoveAction.FromJson("""{"id":"m","kind":"pon","tile":"5m","consumed":["0m","5m"],"target":3}""");
        var response = new DisplayTurn(Key, Turn.Deadline, new([pon, pass], true, []), false, Cloud);
        var position = State.FromJson("""
            {"match_format":"east_only","round_wind":"E","round_number":1,"honba":0,"sticks":0,
             "self":0,"dealer":1,"scores":[25000,25000,25000,25000],"riichi":[false,false,false,false],
             "hand":["1m","2m","3m","4m","0m","5m","6p","7p","8p","1s","2s","3s","4s"],
             "draw":null,"discards":[[],[],[],[]],"melds":[[],[],[],[]],"dora_indicators":[]}
            """);
        return Live with { Turn = response, Position = position };
    }

    [Theory]
    [InlineData(RevocationReason.Disconnected)]
    [InlineData(RevocationReason.LostFocus)]
    [InlineData(RevocationReason.Stopped)]
    public void RetiredGenerationCannotReturn(RevocationReason reason)
    {
        display.Present(Live);
        display.Revoke(Key.Session, null, reason);
        display.Present(Live);
        Assert.False(panel.HasPosition);
        Assert.Null(display.Overlay.Panel);
        Assert.Empty(review.Groups);
        display.Select();
        display.Present(Live);
        Assert.False(panel.HasPosition);
        var next = new TableSession(TableSourceKind.AkagiLog, 2);
        display.Present(Live with { Session = next, Turn = Turn with { Key = new(next, Key.DecisionId) } });
        display.Revoke(Key.Session, null, reason);
        Assert.True(panel.HasTurn);
        Assert.Null(display.Current.Turn!.Primary);
        Assert.Equal(2, review.Current!.Key.Generation);
    }

    [Fact]
    public void ReviewIsSeparateFromLiveAndTrial()
    {
        display.Present(Live);
        display.Present(Live with { Trial = new(Key, Five) });
        var row = Assert.Single(Assert.Single(review.Groups).Rows);
        Assert.Contains("赤五万", row.Detail.Recommendation);
        Assert.Equal("未记录", row.Detail.Played);
        display.Revoke(Key.Session, Key, RevocationReason.Superseded);
        display.Present(Live with { Sequence = 3, Turn = Turn with { Key = Key with { DecisionId = "web-1/2/9" } } });
        display.Choose(row.Key);
        display.Revoke(Key.Session, Key, RevocationReason.Expired);
        Assert.Equal(2, review.Groups.Length);
        Assert.Equal(row.Key, review.Current!.Key);
        Assert.False(panel.HasTrial);
        Assert.Null(display.Current.Turn!.Primary);
        Assert.Equal("web-1/2/9", display.Current.Turn.Key.DecisionId);
    }

    [Fact]
    public async Task RefuseUnwiredOrPathArgument()
    {
        foreach (var args in new[] { new[] { "--synthetic-log" }, new[] { "--synthetic-log", "path" } })
        {
            var mode = await StartupRouter.RunAsync("", args, (_, _) => throw new Exception(),
                () => throw new Exception(), null, default);
            Assert.Equal(args.Length == 1 ? StartupMode.Unavailable : StartupMode.InvalidArguments, mode);
        }
    }
}
