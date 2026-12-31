using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.GameState;
using MahjongCodex.Scoring;
using MahjongCodex.WebMatch;
using Xunit;

namespace MahjongCodex.WebFlow.Tests.Task222;

public partial class Special
{
    public static IEnumerable<object[]> Clips() =>
        from wind in new[] { "east", "south" }
        from topic in new[] { "chi", "pon", "kan", "seat", "orphans", "pairs", "pass", "pressure", "placement" }
        select new object[] { wind, topic };

    [Theory]
    [MemberData(nameof(Clips))]
    public void Checkpoints(string wind, string topic)
    {
        var clip = Read($"TASK-118/partial/{wind}-{topic}.json");
        var tracker = new Tracker(Session, "clip", clip.GetProperty("format").GetString()!);
        var checkpoints = clip.GetProperty("checkpoints").EnumerateArray().ToDictionary(x => x.GetProperty("seq").GetInt32());
        var passed = PassedWin.Clear;
        int index = 0;
        foreach (var e in clip.GetProperty("events").EnumerateArray())
        {
            var raw = tracker.Feed(EventRow(++index, e));
            if (e.GetProperty("type").GetString() == "tsumo" && e.GetProperty("actor").GetInt32() == 0)
                passed = passed.OwnDraw(raw.State!.Riichi!.Value[0]);
            if (!checkpoints.Remove(index, out var point)) continue;
            var expected = point.GetProperty("expected").Deserialize<string[]>()!;
            var last = raw.Prefix[^1];
            var phase = last.Kind is "chi" or "pon" ? "after_call" : last.Kind;
            bool reaction = last.Actor != 0;
            var w = new ActionWindow(phase, reaction ? last.Actor : null,
                reaction ? last.Move!.Tile ?? last.Move.Consumed[0] : null,
                [.. expected.Where(k => k != "discard")]);
            var result = new Rules().Inspect(raw.State!, w, passed, new(KanWin: phase == "ankan" ||
                topic == "kan" && phase == "draw" && raw.State!.DoraIndicators.Length == 2)).Legal;
            Assert.Equal(expected.Length > 0, result.Complete);
            Assert.Equal(expected.Order(), result.Actions.Select(a => a.Kind).Distinct().Order());
            if (expected.Length == 0) Assert.Equal("no_decision", Assert.Single(result.Reasons));
            if (topic == "pass" && expected.Contains("ron") && passed == PassedWin.Clear)
            {
                bool? locked = raw.State!.Riichi!.Value[0];
                Assert.Equal(wind == "south", locked);
                Assert.Equal(locked == true ? 24000 : 25000, raw.State.Scores[0]);
                Assert.Equal(locked == true ? 1 : 0, raw.State.Sticks);
                passed = passed.Decline(true, locked);
            }
            if (topic == "chi" && phase == "after_call")
            {
                string suit = wind == "east" ? "m" : "s";
                Assert.DoesNotContain(result.Actions, a => a.Move.Tile!.Code == "4" + suit || a.Move.Tile.Code == "7" + suit);
                Assert.Contains(result.Actions, a => a.Move.Tile!.Code == "5" + suit);
            }
        }
        Assert.Empty(checkpoints);
    }

    public static IEnumerable<object[]> Matches() =>
        from task in Enumerable.Range(122, 4)
        from number in Enumerable.Range(1, 4)
        select new object[] { task, number };

    // TASK-124 private synthetic ledger. Zero deltas alone cannot tell all-ready from none-ready.
    private static readonly string[][] Ready =
    [
        ["0", "12", "02", "1", "13"], ["", "123", "23", "01"],
        ["12", "1", "02", "13", "12", "123", "02", "13", "31"],
        ["0123", "23", "0", "03", "01", "3", "12", "03", "1"]
    ];

    [Theory]
    [MemberData(nameof(Matches))]
    public void Boundaries(int task, int number)
    {
        var record = Read($"TASK-{task}/matches/complex-{task}-{number:00}.json");
        var format = number <= 2 ? "east_only" : "hanchan";
        Assert.Equal(format, record.GetProperty("format").GetString());
        var tracker = new Tracker(Session, "match", format);
        var matcher = new Matcher();
        Transition? next = null;
        int index = 0, draws = 0, supplements = 0, extensions = 0;
        HashSet<string> kans = [];
        int? supplementAt = null, remaining = null;
        foreach (var e in record.GetProperty("events").EnumerateArray())
        {
            var row = EventRow(++index, e);
            var raw = tracker.Feed(row);
            Assert.Null(matcher.Feed(row, raw, Now));
            var s = raw.State!;
            var kind = e.GetProperty("type").GetString();
            if (kind == "start_kyoku" && next != null)
            {
                Assert.Equal(new NextHand(s.RoundWind!, s.RoundNumber!.Value, s.Dealer!.Value, s.Honba!.Value), next.NextHand);
                Assert.Equal(next.Scores!.Value, s.Scores.Select(v => v!.Value));
                Assert.Equal(next.Sticks, s.Sticks);
            }
            if (kind is "ankan" or "daiminkan" or "kakan")
            {
                Assert.True(kans.Add(kind));
                var group = Assert.Single(s.Melds[0]);
                Assert.Equal(kind, group.Kind);
                Assert.Equal(13, s.EffectiveCount);
                Assert.Equal(10, s.Hand.Length);
                if (kind != "ankan")
                    Assert.Contains(s.Discards[group.Target!.Value], d => d.CalledBy == 0 &&
                        d.Tile == (kind == "kakan" ? group.Consumed[0] : group.Tile));
                supplementAt = index + 2;
                remaining = s.Remaining;
            }
            if (index == supplementAt - 1) Assert.Equal("dora", kind);
            if (index == supplementAt)
            {
                Assert.Equal("tsumo", kind);
                Assert.Equal(remaining - 1, s.Remaining);
                Assert.Equal(2, s.DoraIndicators.Length);
                Assert.Equal(14, s.EffectiveCount);
                Assert.True(tracker.Context?.Scoring.KanWin);
                supplements++;
            }
            if (kind is not ("hora" or "ryukyoku")) continue;
            var deltas = e.GetProperty("deltas").Deserialize<int[]>()!;
            Outcome outcome;
            if (kind == "ryukyoku")
            {
                Assert.Equal(0, s.Remaining);
                Assert.Equal("unknown", Match.Resolve(s, new("draw"), Room).Action);
                var ready = Ready[number - 1][draws++];
                for (int seat = 0; seat < 4; seat++)
                    Assert.Equal(ready.Length is 0 or 4 ? 0 : ready.Contains(seat.ToString())
                        ? 3000 / ready.Length : -3000 / (4 - ready.Length), deltas[seat]);
                outcome = new("draw", DealerTenpai: ready.Contains(s.Dealer.ToString()!));
            }
            else
            {
                var win = raw.Prefix[^1];
                int target = e.GetProperty("target").GetInt32();
                Assert.Equal(task == 122 ? "ron" : "tsumo", win.Kind);
                Assert.Equal(target, win.Move!.Target);
                if (task == 122)
                {
                    Assert.Equal(target, raw.Prefix[^2].Actor);
                    Assert.Equal(raw.Prefix[^2].Move!.Tile, win.Move.Tile);
                    Assert.Equal(-deltas[target], deltas[win.Actor]);
                    Assert.True(deltas[target] < 0);
                }
                // Recorded deltas include the pot, Resolve pays it once.
                deltas[win.Actor] -= s.Sticks!.Value * 1000;
                outcome = new("win", win.Actor);
            }
            Assert.Equal(0, deltas.Sum());
            next = Match.Resolve(Paid(s, deltas), outcome, Room);
            if (next.Action == "extend")
            {
                Assert.True(next.Scores!.Value.Max() < 30000);
                Assert.Equal(format == "east_only" ? "S" : "W", next.NextHand!.RoundWind);
                extensions++;
            }
            if (task == 125 && next.Action == "end")
            {
                Assert.Equal("target", next.Reason);
                Assert.NotEqual(s.Scores.IndexOf(s.Scores.Max()), next.Ranking!.Value[0]);
            }
        }
        Assert.Equal("end", next!.Action);
        Assert.Equal(record.GetProperty("final_scores").Deserialize<int[]>(), next.Scores!.Value);
        Assert.Equal(0, next.Sticks);
        Assert.Equal(task == 123 ? 3 : 0, supplements);
        Assert.Equal(task == 124 ? Ready[number - 1].Length : 0, draws);
        Assert.Equal(task == 125 ? (number % 2 == 1 ? 1 : 2) : 0, extensions);
    }
}
