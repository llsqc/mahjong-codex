using MahjongCodex.App.Batch23;
using MahjongCodex.App.Demo;
using MahjongCodex.App.IntegratedDemo;
using MahjongCodex.Domain;
using Xunit;
using Xunit.Abstractions;

namespace MahjongCodex.App.Tests.Batch23;

[CollectionDefinition("MatchBridge", DisableParallelization = true)]
public sealed class BridgeCollection { }

[Collection("MatchBridge")]
public sealed class FullMatchTests(ITestOutputHelper output)
{
    [Fact]
    public async Task EndGameCommitsOnlyAnExactSequenceAndReopensIt()
    {
        var scratch = Path.GetFullPath("../../../../../../scratch", AppContext.BaseDirectory);
        var home = Directory.CreateDirectory(Path.Combine(scratch, $"batch23-{Guid.NewGuid():N}"));
        var library = home.CreateSubdirectory("demo-v1").FullName;
        foreach (var file in Directory.GetFiles(Path.Combine(scratch, "demo-v1"), "demo-*.json"))
            File.Copy(file, Path.Combine(library, Path.GetFileName(file)));

        var previousStart = MatchBridge.Start;
        var previousLast = MatchBridge.LastCompleted;
        try
        {
            var matches = await DemoLibrary.LoadAsync(library, default);
            Assert.Equal(20, matches.Length);
            Assert.Equal(140, matches.Sum(m => m.Hands.Length));
            Assert.Equal(13826, matches.Sum(m => m.EventCount));
            Assert.Equal(10, matches.Count(m => m.Format == "east_only"));
            Assert.Equal(10, matches.Count(m => m.Format == "hanchan"));
            MatchComposition.Configure(home.FullName);
            Assert.Null(MatchBridge.LastCompleted!(matches));
            var first = matches[0];
            using (var interrupted = MatchBridge.Start!(first))
            {
                Assert.True(interrupted.Next(out _, out _));
                Assert.False(interrupted.Saved);
            }
            Assert.Null(MatchBridge.LastCompleted(matches));

            var original = first.Hands[0];
            var different = original.Turns[0] with { Seq = original.Turns[0].Seq + 1 };
            var altered = first with { Hands = first.Hands.SetItem(0,
                original with { Turns = original.Turns.SetItem(0, different) }) };
            using (var mismatch = MatchBridge.Start(altered))
            {
                Assert.Throws<InvalidDataException>(() => mismatch.Next(out _, out _));
                Assert.False(mismatch.Saved);
            }
            Assert.Null(MatchBridge.LastCompleted(matches));

            // A file blocking the journal directory must not turn completion into a false save.
            var blocked = Path.Combine(home.FullName, "match-journal-v1");
            File.WriteAllText(blocked, "untouched");
            using (var unsaved = MatchBridge.Start(first))
            {
                foreach (var turn in first.Hands.SelectMany(h => h.Turns))
                    Assert.True(unsaved.Next(out _, out _));
                Assert.False(unsaved.Next(out _, out _));
                Assert.False(unsaved.Saved);
                Assert.Equal("untouched", File.ReadAllText(blocked));
            }
            File.Delete(blocked);

            int decisions = 0;
            foreach (var match in matches)
            {
                using var run = MatchBridge.Start(match);
                for (int h = 0; h < match.Hands.Length; h++)
                for (int t = 0; t < match.Hands[h].Turns.Length; t++)
                {
                    Assert.True(run.Next(out int hand, out int turn));
                    Assert.Equal((h, t), (hand, turn));
                    Assert.False(run.Saved);
                    decisions++;
                }
                Assert.False(run.Next(out _, out _));
                Assert.True(run.Saved);
                Assert.False(run.Next(out _, out _));
                MatchComposition.Configure(home.FullName);
                Assert.Equal(match.Id, MatchBridge.LastCompleted(matches));
            }
            using (var stopped = MatchBridge.Start(first))
                Assert.True(stopped.Next(out _, out _));
            Assert.Equal(matches[^1].Id, MatchBridge.LastCompleted(matches));
            Assert.Equal(1498, decisions);
            // Run the real presentation controller using manual ticks, without an application window.
            using (var controller = new DemoController(matches, new MonotonicClock(TimeProvider.System)))
            {
                var command = controller.Commands.DemoCommand!;
                command.Execute("start");
                Assert.True(controller.Current.Demo!.Playing);
                var start = controller.Current.Sequence;
                command.Execute("play");
                controller.Tick();
                Assert.Equal(start, controller.Current.Sequence);
                command.Execute("stop");
                Assert.Null(controller.Current.Turn);
                Assert.Equal(matches[^1].Id, MatchBridge.LastCompleted(matches));
                command.Execute("start");
                foreach (var turn in first.Hands.SelectMany(h => h.Turns))
                {
                    var s = controller.Current;
                    Assert.Equal(turn.Seq, s.Sequence);
                    Assert.True(s.Demo!.Playing);
                    Assert.Null(s.Demo.ActualText);
                    Assert.Null(s.Demo.FinalScores);
                    Assert.Null(s.Demo.Settlement);
                    Assert.False(s.History is { Length: > 0 });
                    controller.Tick();
                }
                Assert.False(controller.Current.Demo!.Playing);
                Assert.Equal(first.Id, MatchBridge.LastCompleted(matches));
                command.Execute("review");
                Assert.Equal(first.Hands[0].Turns[0].Seq, controller.Current.Sequence);
            }

            MatchComposition.Configure(home.FullName);
            using var reopened = new DemoController(matches, new MonotonicClock(TimeProvider.System));
            reopened.SelectMatch(1);
            reopened.Commands.DemoCommand!.Execute("recent");
            var entries = reopened.Current.History!.Value;
            Assert.Equal(first.Hands.Sum(h => h.Turns.Length), entries.Length);
            Assert.Equal(first.Hands[0].Turns[0].Entry.Key, reopened.Current.SelectedHistory);
            Assert.Contains(entries, e => e.Played != null && e.Recommended != null);
            reopened.Commands.SelectHistory!.Execute(entries[^1].Key);
            Assert.Equal(first.Hands[^1].Turns[^1].Seq, reopened.Current.Sequence);
            output.WriteLine($"20 matches / 140 hands / {decisions} decisions / {matches.Sum(x => x.EventCount)} events");
        }
        finally
        {
            MatchBridge.Start = previousStart;
            MatchBridge.LastCompleted = previousLast;
            home.Delete(recursive: true);
        }
    }
}
