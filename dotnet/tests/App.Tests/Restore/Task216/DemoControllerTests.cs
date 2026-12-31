using System.Collections.Immutable;
using MahjongCodex.App.Demo;
using MahjongCodex.App.IntegratedDemo;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using Xunit;

namespace MahjongCodex.App.Tests.Restore.Task216;

public class DemoControllerTests
{
    private sealed class Clock : IClock { public TimeSpan Now => TimeSpan.FromSeconds(1); }
    private static readonly Lazy<Task<ImmutableArray<DemoMatch>>> Library = new(() =>
        DemoLibrary.LoadAsync(Path.GetFullPath("../../../../../../scratch/demo-v1", AppContext.BaseDirectory), default));

    [Fact]
    public async Task AllMatchesAndHistoryAreOfflineAndBoundToOneTurn()
    {
        var matches = await Library.Value;
        Assert.Equal(20, matches.Length);
        using var c = new DemoController(matches, new Clock());
        int total = 0, recommendations = 0;
        for (int i = 0; i < matches.Length; i++)
        {
            var old = c.Current.SelectedHistory;
            c.SelectMatch(i);
            c.Commands.SelectHistory!.Execute(old);
            Assert.Equal(matches[i].Hands[0].Turns[0].Entry.Key, c.Current.SelectedHistory);
            var turns = matches[i].Hands.SelectMany(h => h.Turns).ToArray();
            Assert.Equal(turns.Select(t => t.Entry.Key), c.Current.History!.Value.Select(e => e.Key));
            foreach (var turn in turns)
            {
                c.Commands.SelectHistory.Execute(turn.Entry.Key);
                var s = c.Current;
                Assert.False(s.Live || s.Ready || s.Connected);
                Assert.Null(s.Session);
                Assert.Same(turn.Entry.Position, s.Position);
                Assert.Equal(turn.Entry.Key, s.SelectedHistory);
                Assert.Equal(turn.Seq, s.Sequence);
                Assert.Equal(turn.Entry.Key.Turn, s.Demo!.TurnNumber);
                Assert.True(s.Turn!.Legal.Complete);
                var reference = Assert.IsType<Suggestion>(s.Turn.Akagi);
                Assert.Equal(AdviceSource.Offline, reference.Source);
                Assert.True(s.Turn.Allows(reference.Action));
                Assert.Equal(s.Turn.Key, reference.Key);
                Assert.Contains(turn.Notes, n => n.Seq == turn.Seq && n.Akagi == s.Demo.AkagiText);
                Assert.Equal(turn.Entry.Played, s.History!.Value.Single(e => e.Key == turn.Entry.Key).Played);
                Assert.All(s.Turn.Candidates!.Value, row =>
                {
                    Assert.True(s.Turn.Allows(row.Action));
                    Assert.NotNull(row.Shanten);
                    Assert.Equal(row.UnseenUpper, row.Improvements!.Value.Sum(x => x.Unseen));
                    Assert.Equal(3, row.Risks!.Value.Select(r => r.Seat).Distinct().Count());
                    Assert.All(row.Risks.Value, r => Assert.Contains("放铳危险度", r.Estimate));
                });
                if (s.Turn.Primary is { } p)
                {
                    Assert.Equal(AdviceSource.Offline, p.Source);
                    Assert.Equal(s.Turn.Key, p.Key);
                    Assert.True(s.Turn.Allows(p.Action));
                    Assert.Contains(turn.Notes, n => n.Seq == turn.Seq && n.Codex == s.Demo.CodexText);
                    recommendations++;
                }
                total++;
            }
        }
        Assert.Equal(1498, total);
        Assert.Equal(1498, recommendations);
    }

    [Fact]
    public async Task PlaybackAndNavigationClearOldChoicesAtomically()
    {
        var match = (await Library.Value)[0];
        using var c = new DemoController([match], new Clock());
        var commands = c.Commands;
        void Run(string name) => commands.DemoCommand!.Execute(name);
        var original = c.Current.Turn!;
        var trial = new TrialSelection(original.Key, original.Legal.Actions[0]);
        commands.SelectTrial!.Execute(trial);
        Assert.Equal(trial, c.Current.Trial);
        foreach (var mode in new[] { "other", "call" })
        {
            Run(mode);
            Assert.Equal(mode, c.Current.Demo!.Mode);
            Assert.Null(c.Current.Turn);
            Assert.Null(c.Current.Trial);
            Assert.Null(c.Current.Demo.CodexText);
        }
        Run("self");
        commands.SelectTrial.Execute(trial);
        Assert.Null(c.Current.Trial);
        Run("play");
        c.Tick();
        Assert.Equal(2, c.Current.Demo!.TurnNumber);
        Run("play");
        c.Tick();
        Assert.Equal(2, c.Current.Demo.TurnNumber);
        int changes = 0;
        c.Changed += (_, _) => changes++;
        var key = match.Hands[1].Turns[^1].Entry.Key;
        commands.SelectHistory!.Execute(key);
        Assert.Equal(1, changes);
        Assert.Equal(key, c.Current.SelectedHistory);
        Run("play");
        Assert.Equal(1, c.Current.Demo.TurnNumber);
        c.Seek(match.Hands[1].Turns.Length - 2);
        Run("play");
        c.Tick();
        Assert.False(c.Current.Demo.Playing);
        c.Tick();
        Assert.Equal(key, c.Current.SelectedHistory);
        Run("next");
        Assert.Equal(match.Hands[2].Turns[0].Entry.Key, c.Current.SelectedHistory);
        c.SelectHand(0);
        c.SetPreferences(new(Layout: BaseLayout.Detailed));
        Run("next");
        Assert.Equal(BaseLayout.Detailed, c.Current.Preferences!.Layout);
        int requests = 0;
        c.HomeRequested += (_, _) => requests++;
        c.OverlayRequested += (_, _) => requests++;
        Run("overlay");
        Run("home");
        Assert.Equal(2, requests);
        Run("play");
        c.Dispose();
        var before = c.Current;
        c.Tick();
        Run("other");
        Assert.Same(before, c.Current);
    }

    [Fact]
    public async Task UnprovedOrAmbiguousNotesDoNotBecomeAdvice()
    {
        var match = (await Library.Value)[0];
        var hand = match.Hands[0];
        var turn = hand.Turns[0];
        var note = turn.Notes.Single(n => n.Kind == "decision");
        foreach (var notes in new ImmutableArray<DemoNote>[] { [], [note, note], [note with { Seq = turn.Seq + 1 }],
            [note with { Akagi = "手切?", Codex = "摸切?" }], [note with { Kind = "highlight" }] })
        {
            var edited = match with { Hands = [hand with { Turns = [turn with { Notes = notes }] }] };
            using var c = new DemoController([edited], new Clock());
            Assert.Null(c.Current.Turn!.Primary);
            Assert.Null(c.Current.Turn.Akagi);
            Assert.Null(c.Current.Demo!.Explanation);
            Assert.Null(c.Current.History!.Value[0].Recommended);
        }
    }
}
