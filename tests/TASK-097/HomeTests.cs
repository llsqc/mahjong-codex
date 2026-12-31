using System.Collections.Immutable;
using MahjongCodex.App.Demo;
using MahjongCodex.App.IntegratedDemo;
using MahjongCodex.Desktop.Comparison;
using MahjongCodex.Desktop.History;
using MahjongCodex.Desktop.MainPanel;
using MahjongCodex.Desktop.Overlay;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;

public class HomeTests
{
    static readonly string Root = Path.GetFullPath("../../../../../scratch/demo-v1", AppContext.BaseDirectory);
    static readonly Lazy<Task<ImmutableArray<DemoMatch>>> Library = new(() => DemoLibrary.LoadAsync(Root, default));

    [Fact]
    public async Task SameTurnAcrossMatchesAndReplayNeverReuseAdvice()
    {
        var matches = await Library.Value;
        var clock = new ManualClock(TimeSpan.FromSeconds(1));
        using var c = new DemoController(matches, clock);
        var panel = new PanelModel(new(), c.Commands);
        var history = new HistoryViewModel(c.Commands);
        var overlay = new OverlayPresenter(c.Commands, clock);
        var ids = new HashSet<DecisionKey>();
        void Check(int match, int index)
        {
            var expected = matches[match].Hands[0].Turns[index];
            var frame = Preview.ForPanel(c.Current, clock.Now);
            panel.Present(frame);
            history.Present(c.Current);
            overlay.Present(frame);
            var t = frame.Turn!;
            Assert.True(ids.Add(t.Key));
            Assert.StartsWith(matches[match].Id + "/", t.Key.DecisionId);
            Assert.Equal(expected.Entry.Key, history.Current!.Key);
            Assert.Same(expected.Entry.Position, frame.Position);
            Assert.Equal(expected.Seq, frame.Sequence);
            Assert.Equal(index + 1, frame.Demo!.TurnNumber);
            Assert.False(frame.Ready || frame.Live || panel.HasTrial);
            Assert.Equal(t.Key, t.Primary!.Key);
            Assert.Equal(t.Primary.Action.Move.Tile, overlay.Panel!.Tile);
            Assert.Equal(t.Key, ComparisonModel.Create(frame, clock.Now, c.Commands)!.Key);
            Assert.All(panel.Options, option => Assert.Equal(t.Key, option.Selection.Key));
        }
        Check(0, 0);
        var old = c.Current.Turn!;
        var trial = new TrialSelection(old.Key, old.Legal.Actions[0]);
        c.Commands.SelectTrial!.Execute(trial);
        Assert.Equal(trial, c.Current.Trial);
        c.SelectMatch(10);
        Check(10, 0);
        var current = c.Current;
        c.Commands.SelectTrial.Execute(trial);
        c.Commands.SelectHistory!.Execute(matches[0].Hands[0].Turns[1].Entry.Key);
        Assert.Same(current, c.Current);
        var stale = current with { Turn = current.Turn! with
            { Primary = old.Primary, Codex = old.Codex, Akagi = old.Akagi }, Trial = trial };
        var filtered = Preview.ForPanel(stale, clock.Now);
        Assert.Null(filtered.Turn!.Primary);
        Assert.Null(filtered.Turn.Codex);
        Assert.Null(filtered.Turn.Akagi);
        Assert.Null(filtered.Trial);
        c.Commands.DemoCommand!.Execute("play");
        c.Tick();
        Check(10, 1);
        c.Commands.DemoCommand.Execute("play");
        var paused = c.Current;
        c.Tick();
        Assert.Same(paused, c.Current);
        c.Commands.SelectHistory.Execute(matches[10].Hands[0].Turns[0].Entry.Key);
        Check(10, 0);
        c.SelectMatch(0);
        Check(0, 0);
        c.Commands.SelectTrial.Execute(trial);
        Assert.Null(c.Current.Trial);
        c.Commands.DemoCommand.Execute("other");
        var revoked = Preview.ForPanel(c.Current, clock.Now);
        panel.Present(revoked);
        overlay.Present(revoked);
        Assert.False(panel.HasTurn);
        Assert.Empty(panel.Options);
        Assert.Null(overlay.Panel!.Primary);
        Assert.Null(ComparisonModel.Create(revoked, clock.Now, c.Commands));
        c.Commands.DemoCommand.Execute("self");
        Check(0, 0);
        overlay.Hide();
        Assert.Null(overlay.Panel);
    }

    [Fact]
    public async Task MissingAnnotationOnSecondMatchClearsPreviousRecommendation()
    {
        var matches = await Library.Value;
        var second = matches[10];
        var hand = second.Hands[0];
        var missing = hand.Turns[0] with { Notes = [] };
        var edited = second with { Hands = [hand with { Turns = [missing] }] };
        var clock = new ManualClock(TimeSpan.FromSeconds(1));
        using var c = new DemoController([matches[0], edited], clock);
        var overlay = new OverlayPresenter(c.Commands, clock);
        overlay.Present(Preview.ForPanel(c.Current, clock.Now));
        Assert.NotNull(overlay.Panel!.Tile);
        c.SelectMatch(1);
        var current = Preview.ForPanel(c.Current, clock.Now);
        overlay.Present(current);
        Assert.Null(current.Turn!.Primary);
        Assert.Null(current.Demo!.Explanation);
        Assert.Null(current.History!.Value.Single().Recommended);
        Assert.Null(overlay.Panel!.Tile);
        Assert.Null(overlay.Panel.Split);
        Assert.Null(ComparisonModel.Create(current, clock.Now, c.Commands)!.Focus);
    }
}
