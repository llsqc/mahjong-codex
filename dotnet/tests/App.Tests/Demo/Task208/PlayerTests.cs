using System.Collections.Immutable;
using MahjongCodex.App.Demo;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using Xunit;

namespace MahjongCodex.App.Tests.Demo.Task208;

public sealed class PlayerTests
{
    private sealed class Timer : IPlaybackTimer
    {
        public event EventHandler? Tick;
        public bool Running { get; private set; }
        public EventHandler? Callback => Tick;
        public void Start() => Running = true;
        public void Stop() => Running = false;
        public void Fire() => Tick?.Invoke(this, EventArgs.Empty);
    }

    private static DemoTurn Turn(int seq) =>
        new(seq, new(new(1, "1", seq), TableSourceKind.AkagiLog), []);

    private static DemoMatch Match(int id)
    {
        DemoHand Hand(int h, int count) => new($"场{id}局{h}",
            [.. Enumerable.Range(id * 100 + h * 10, count).Select(Turn)],
            $"结算{id}-{h}", [id, h, 3, 4], []);
        return new($"demo-{id:00}", "同名", id % 2 == 1 ? "east_only" : "hanchan",
            "ordinary", [Hand(1, 3), Hand(2, 1)], [id, 5, 6, 7], 10);
    }

    [Fact]
    public void AllTwentySelectionsPublishConsistentFrames()
    {
        var timer = new Timer();
        using var p = new DemoPlayer([.. Enumerable.Range(1, 20).Select(Match)], timer);
        Assert.Equal(20, p.MatchLabels.Distinct().Count());
        p.Changed += (_, _) =>
        {
            Assert.Contains(p.Hand.Label, p.HandLabels[p.HandIndex]);
            Assert.Equal(p.Match.Hands[p.HandIndex].Turns[p.TurnIndex], p.Turn);
            Assert.Contains($"事件 {p.Turn.Seq}", p.Frame.Progress);
            Assert.Equal(p.Hand.Settlement, p.Frame.Settlement);
        };
        for (int i = 1; i <= 20; i++)
        {
            p.SelectMatch(i - 1);
            Assert.Equal(0, p.HandIndex);
            Assert.Equal(0, p.TurnIndex);
            Assert.Equal(i * 100 + 10, p.Turn.Seq);
            Assert.StartsWith($"本人  {i}　", p.Frame.Final);
            Assert.Contains("下家  1", p.Frame.After);
            p.Toggle();
            timer.Fire();
            p.SelectHand(1);
            Assert.False(timer.Running);
            Assert.Equal(0, p.TurnIndex);
            Assert.Equal(i * 100 + 20, p.Turn.Seq);
            Assert.Contains("下家  2", p.Frame.After);
            Assert.False(p.CanPlay);
            p.Toggle();
            Assert.False(timer.Running);
        }
    }

    [Fact]
    public void SeekClampsAndIgnoresInvalidSelections()
    {
        using var p = new DemoPlayer([Match(1)], new Timer());
        p.Seek(int.MaxValue);
        p.SelectHand(-1);
        p.SelectMatch(1);
        p.SelectHand(2);
        p.SelectMatch(-1);
        Assert.Equal(2, p.TurnIndex);
        Assert.False(p.CanForward);
        p.Seek(int.MinValue);
        Assert.False(p.CanBack);
        Assert.Equal(0, p.TurnIndex);
    }

    [Fact]
    public void StopsAtLastReplaysAndPausesOnScrubOrMatchChange()
    {
        var timer = new Timer();
        using var p = new DemoPlayer([Match(1), Match(2)], timer);
        p.Toggle();
        timer.Fire();
        Assert.Equal(1, p.TurnIndex);
        p.Toggle();
        timer.Fire();
        Assert.Equal(1, p.TurnIndex);
        p.Toggle();
        timer.Fire();
        timer.Fire();
        Assert.False(timer.Running);
        Assert.Equal(2, p.TurnIndex);
        Assert.Equal("重播", p.PlayLabel);
        p.Toggle();
        Assert.Equal(0, p.TurnIndex);
        p.Seek(1);
        timer.Fire();
        Assert.False(p.Playing);
        Assert.Equal(1, p.TurnIndex);
        p.Toggle();
        p.SelectMatch(1);
        timer.Fire();
        Assert.Equal(210, p.Turn.Seq);
        Assert.False(timer.Running);
    }

    [Fact]
    public void DisposeDetachesTimerAndRejectsLateTicks()
    {
        var timer = new Timer();
        var p = new DemoPlayer([Match(1)], timer);
        p.Toggle();
        var stale = timer.Callback!;
        p.Dispose();
        p.Dispose();
        stale(timer, EventArgs.Empty);
        p.Toggle();
        p.Seek(2);
        Assert.Null(timer.Callback);
        Assert.False(timer.Running);
        Assert.Equal(0, p.TurnIndex);
    }

    [Fact]
    public void RedDrawIsSeparatedOnceAndMeldAndPlayedArePreserved()
    {
        var position = State.FromJson("""
            {"match_format":"east_only","round_wind":"E","round_number":1,"honba":0,"sticks":0,
             "self":0,"dealer":0,"scores":[25000,null,25000,25000],
             "hand":["0m","1m","2m","3m","4m","5m","6m","7m","8m","9m","1z"],"draw":"0m",
             "discards":[[],["1s"],[],[]],"melds":[[{"kind":"pon","tile":"5p",
             "consumed":["0p","5p"],"target":1}],[],[],[]],"dora_indicators":["3s"]}
            """);
        var played = MahjongCodex.Domain.Action.FromJson("""
            {"id":"d","kind":"discard","tile":"0m","tsumogiri":true}
            """);
        var turn = Turn(11);
        using var p = PlayerWith(turn with { Entry = turn.Entry with { Position = position, Played = played } });
        var frame = p.Frame;
        Assert.Equal(11, frame.Tiles.Length);
        Assert.True(frame.Tiles[^1].Draw);
        Assert.Equal("0m", Assert.Single(frame.Tiles.Where(t => t.Draw)).Tile!.Code);
        Assert.Contains("赤五万", frame.Played);
        Assert.Contains("摸切", frame.Played);
        var meld = Assert.Single(frame.Seats[0].Melds);
        Assert.Equal("碰", meld.Name);
        Assert.Equal(["0p", "5p", "5p"], meld.Tiles.Select(t => t.Code));
        Assert.Equal("未知", frame.Seats[1].Points);
        Assert.Equal("1s", Assert.Single(frame.Seats[1].River).Tile.Code);
        p.Seek(1);
        Assert.Empty(p.Frame.Tiles);
        Assert.Empty(p.Frame.Seats);
        Assert.Equal("未知", p.Frame.Played);
    }

    private static DemoPlayer PlayerWith(DemoTurn turn)
    {
        var match = Match(1);
        var hand = match.Hands[0] with { Turns = [turn, Turn(12)], Notes = turn.Notes };
        return new([match with { Hands = [hand] }], new Timer());
    }

    [Fact]
    public void NotesAreScopedAndNeverSupplyPlayed()
    {
        using var p = PlayerWith(Turn(11) with { Notes = [
            new(11, "decision", "本巡", "碰", null, "过"),
            new(13, "decision", "别巡", null, "吃", "碰")] });
        Assert.Equal("未知", p.Frame.Played);
        Assert.Equal("碰", p.Frame.Akagi);
        Assert.Equal("未知", p.Frame.Codex);
        Assert.Equal("本巡", p.Frame.Comment);
        Assert.Equal(2, p.Frame.Highlights.Length);
        p.Seek(1);
        Assert.Equal("未知", p.Frame.Akagi);
        Assert.Equal("未知", p.Frame.Comment);
        Assert.Empty(p.Frame.Tiles);
    }

    [Fact]
    public void MissingResultsAreUnknownAndSameIndexInNewMatchRefreshesLabels()
    {
        var second = Match(2);
        var hand = second.Hands[0] with { ScoresAfter = default, Settlement = " ", Notes = default };
        using var p = new DemoPlayer([Match(1), second with { Hands = [hand], FinalScores = [] }], new Timer());
        p.SelectMatch(1);
        Assert.Contains(hand.Label, Assert.Single(p.HandLabels));
        Assert.Equal("未知", p.Frame.Settlement);
        Assert.Equal("未知", p.Frame.After);
        Assert.Equal("未知", p.Frame.Final);
        Assert.Equal("未知", Assert.Single(p.Frame.Highlights));
    }

    [Fact]
    public void RejectsUnplayableInputBeforeSubscription()
    {
        var timer = new Timer();
        Assert.Throws<ArgumentException>(() => new DemoPlayer(default, timer));
        Assert.Throws<ArgumentException>(() => new DemoPlayer([Match(1) with { Hands = [] }], timer));
        var empty = Match(1).Hands[0] with { Turns = [] };
        Assert.Throws<ArgumentException>(() => new DemoPlayer([Match(1) with { Hands = [empty] }], timer));
        Assert.Null(timer.Callback);
    }
}
