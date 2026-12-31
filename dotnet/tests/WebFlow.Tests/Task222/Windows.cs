using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using MahjongCodex.GameState;
using MahjongCodex.Scoring;
using MahjongCodex.WebMatch;
using Xunit;

namespace MahjongCodex.WebFlow.Tests.Task222;

public partial class Special
{
    private static readonly TableSession Session = new(TableSourceKind.AkagiLog, 222);
    private static readonly TimeSpan Now = TimeSpan.FromSeconds(1);
    private static readonly MatchRules Room = new(30000, 4, "negative", true, "tenpai",
        true, true, true, true, true, "leader", [0, 1, 2, 3]);

    private static JsonElement Read(string path) => JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../../../../tests", path)));

    private static WebRow EventRow(int index, JsonElement item) => new(RowKind.MjaiEvent, 1, index,
        Now, true, JsonSerializer.SerializeToElement(new { kind = "mjai_event", ts_ms = index, @event = item }));

    public static IEnumerable<object[]> Cases(string file) =>
        Read($"TASK-222/{file}.json").EnumerateArray().Select(c => new object[] {
            c.GetProperty("state").GetProperty("match_format").GetString()!, c.GetProperty("name").GetString()! });

    private static JsonElement Find(string file, string format, string name) =>
        Read($"TASK-222/{file}.json").EnumerateArray().Single(c =>
            c.GetProperty("name").GetString() == name &&
            c.GetProperty("state").GetProperty("match_format").GetString() == format);

    private static ActionWindow Window(JsonElement c) => new(c.GetProperty("phase").GetString()!,
        c.GetProperty("target").Deserialize<int?>(),
        c.GetProperty("tile").GetString() is string code ? new Tile(code) : null,
        [.. c.GetProperty("buttons").Deserialize<string[]>()!]);

    private static string Signature(JsonElement json)
    {
        var move = JsonNode.Parse(json.GetRawText())!.AsObject();
        move.Remove("id");
        if (move["consumed"] is JsonArray tiles)
            move["consumed"] = JsonSerializer.SerializeToNode(tiles.Select(t => t!.GetValue<string>()).Order());
        return JsonSerializer.Serialize(move.OrderBy(p => p.Key).ToDictionary());
    }

    private static void Compare(JsonElement c, LegalActions actual)
    {
        var reasons = c.GetProperty("errors").Deserialize<string[]>()!;
        Assert.Equal(reasons.Length == 0, actual.Complete);
        Assert.Equal(reasons, actual.Reasons);
        Assert.Equal(c.GetProperty("actions").EnumerateArray().Select(Signature).Order(),
            actual.Actions.Select(a => Signature(a.Json)).Order());
    }

    [Theory]
    [MemberData(nameof(Cases), "casebook")]
    public void Casebook(string format, string name)
    {
        var c = Find("casebook", format, name);
        var state = State.FromJson(c.GetProperty("state").GetRawText());
        var w = Window(c);
        var events = new WinEvents(KanWin: w.Phase is "ankan" or "kakan");
        var passed = Enum.Parse<PassedWin>(c.GetProperty("passed").GetString()!, true);
        var rules = new Rules(new("casebook", "strict", "off"));
        var result = rules.Inspect(state, w, passed, events);
        Compare(c, result.Legal);
        var projection = c.GetProperty("projection");
        if (projection.ValueKind == JsonValueKind.Null) return;
        var win = result.Legal.Actions.Single(a => a.Kind == "ron");
        var score = Rules.Settle(state, win, events)!.Score;
        Assert.Equal(1300, score.Deltas[0]);
        Assert.Equal(-1300, score.Deltas[w.Target!.Value]);
        Assert.Equal(projection[0].GetInt32(), 1 + state.Scores.Count(v => v > state.Scores[0]));
        var paid = Paid(state, score.Deltas);
        var next = Match.Resolve(paid, new("win", 0), Room);
        Assert.Equal(projection[1].GetInt32(), next.Ranking!.Value.IndexOf(0) + 1);
        Assert.Equal(projection[2].GetString(), next.Action);
    }

    private static State Paid(State state, IEnumerable<int> deltas)
    {
        var data = JsonNode.Parse(state.Json.GetRawText())!;
        data["scores"] = JsonSerializer.SerializeToNode(state.Scores.Zip(deltas, (v, d) => v + d));
        return State.FromJson(data.ToJsonString());
    }

    [Theory]
    [MemberData(nameof(Cases), "windows")]
    public void VerifiedWindow(string format, string name)
    {
        var c = Find("windows", format, name);
        var tracker = new Tracker(Session, "fixture", format);
        var rows = c.GetProperty("events").EnumerateArray().Select((e, i) => EventRow(i + 1, e)).ToArray();
        foreach (var row in rows[..^1]) tracker.Feed(row);
        var raw = tracker.Feed(rows[^1]);
        Assert.Null(raw.Key);
        Assert.True(JsonElement.DeepEquals(c.GetProperty("state"), raw.State!.Json), name);
        var w = Window(c);
        var scoring = new WinEvents(KanWin: c.GetProperty("kan").GetBoolean(),
            FirstDraw: c.GetProperty("first").GetBoolean());
        var rules = new Rules();
        var legal = rules.Inspect(raw.State, w, PassedWin.Clear, scoring).Legal;
        Compare(c, legal);
        Assert.Contains("buttons", rules.Inspect(raw.State, w with { Buttons = default },
            PassedWin.Clear, scoring).Legal.Reasons);
        var selectedKind = c.GetProperty("actions")[c.GetProperty("pick").GetInt32()].GetProperty("kind").GetString()!;
        Assert.Contains("buttons", rules.Inspect(raw.State, w with { Buttons = w.Buttons.Remove(selectedKind) },
            PassedWin.Clear, scoring).Legal.Reasons);
        if (w.Target != null)
            Assert.Contains("passed_unknown", rules.Inspect(raw.State, w, PassedWin.Unknown, scoring).Legal.Reasons);
        if (name == "ron")
            Assert.Contains("win_unknown", rules.Inspect(raw.State, w, PassedWin.Clear, new()).Legal.Reasons);

        var turn = new TableSnapshot(Session, raw.Sequence, raw.Sync, true, raw.State, raw.Prefix, true,
            tracker.Prefix!.DecisionId, legal, Now + TimeSpan.FromSeconds(5));
        var expected = c.GetProperty("actions")[c.GetProperty("pick").GetInt32()];
        var reply = c.GetProperty("reply");
        BoundReference? Play(TableSnapshot snapshot, object action, TimeSpan now)
        {
            var matcher = new Matcher();
            foreach (var row in rows)
                Assert.Null(matcher.Feed(row, row.Seq == raw.Sequence ? snapshot : null, Now));
            var data = JsonSerializer.SerializeToElement(new { kind = "bot_reaction", ts_ms = 100,
                actor_id = 0, trigger = rows[^1].Data.GetProperty("event"), action });
            var response = new WebRow(RowKind.BotReaction, 1, raw.Sequence + 1, now, true, data);
            var result = matcher.Feed(response, snapshot, now);
            Assert.Null(matcher.Feed(response with { Seq = response.Seq + 1 }, snapshot, now));
            return result;
        }

        Assert.Null(Play(raw, reply, Now));
        Assert.Null(Play(turn, reply, turn.Deadline));
        var wrong = JsonNode.Parse(reply.GetRawText())!;
        if (wrong["consumed"] != null) wrong["consumed"]![0] = "9s";
        else if (wrong["target"] != null) wrong["target"] = 1;
        else wrong["pai"] = "5m";
        Assert.Null(Play(turn, wrong, Now));
        if (name is "pon" or "daiminkan" or "riichi" or "ron" or "kakan")
        {
            var normalFive = JsonNode.Parse(reply.GetRawText())!;
            normalFive["pai"] = "5m";
            Assert.Null(Play(turn, normalFive, Now));
        }
        var bound = Play(turn, reply, Now);
        Assert.NotNull(bound);
        Assert.Equal(turn.Key, bound.Key);
        Assert.Equal(ReferenceSource.BotReaction, bound.Source);
        var selected = legal.Actions.Single(a => a.Id == bound.Value.ActionId);
        Assert.Equal(Signature(expected), Signature(selected.Json));
        if (selected.Kind is "ron" or "tsumo")
        {
            var payment = Rules.Settle(raw.State, selected, scoring);
            Assert.NotNull(payment);
            if (scoring.KanWin)
                Assert.Contains(new Yaku(name == "ron" ? "抢杠" : "岭上开花", 1), payment.Yaku);
        }
    }
}
