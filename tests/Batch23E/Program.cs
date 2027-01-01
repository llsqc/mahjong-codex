using System.Text;
using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Practice;
using MahjongCodex.Replay;
using MahjongCodex.WebStream;

if (Path.GetFileName(Environment.ProcessPath) == "akagi.exe" && args.Length == 0)
{
    File.WriteAllText("stub.started", Environment.CurrentDirectory);
    await Task.Delay(3000);
    return;
}

static void Need(bool condition, string label)
{
    if (!condition) throw new InvalidDataException(label);
}
static string Row(JsonElement e, long stamp) =>
    JsonSerializer.Serialize(new {kind = "mjai_event", ts_ms = stamp, @event = e}) + "\n";
static string Reaction(JsonElement trigger, JsonElement action, long stamp) =>
    JsonSerializer.Serialize(new {kind = "bot_reaction", ts_ms = stamp, actor_id = 0, trigger, action}) + "\n";
static string TypeOf(JsonElement e) => e.GetProperty("type").GetString()!;
static string Code(string tile) => tile switch {
    "E" => "1z", "S" => "2z", "W" => "3z", "N" => "4z", "P" => "5z", "F" => "6z", "C" => "7z",
    _ when tile.EndsWith('r') => "0" + tile[1], _ => tile
};
var random = Guid.NewGuid().ToString("N");
string home = Directory.CreateDirectory(Path.GetFullPath($"scratch/practice-{random}")).FullName;
string path = Path.Combine(Directory.CreateDirectory(Path.Combine(home, "logs", "fixture")).FullName, "inspector.jsonl");
Console.WriteLine(Path.GetFileName(home));
var clock = new Clock();
JsonElement[] Events(int i) => FrozenRows.Read(Path.Combine(args.Single(), "demo-v1"), $"demo-{i:00}", clock, default)
    .Select(row => row.Data.GetProperty("event")).ToArray();
int games = 0, hands = 0, discards = 0, matched = 0, events = 0;
for (int i = 1; i <= 20; i++)
{
    var source = Events(i);
    string format = i <= 5 || i > 10 && i % 2 == 1 ? "east_only" : "hanchan";
    File.WriteAllText(path, Row(source[0], 0) + "old-partial");
    await using var session = new Session(path, format, home, clock);
    File.AppendAllText(path, "-ignored\n");
    await session.Poll(default);
    Need(session.Rows == 0 && !session.Flow.Active, "history boundary");
    var expected = new List<(int,string,bool)>();
    int hand = 0;
    var buffer = new StringBuilder();
    for (int j = 0; j < source.Length; j++)
    {
        var e = source[j];
        if (TypeOf(e) == "start_kyoku") hand++;
        if (TypeOf(e) == "dahai" && e.GetProperty("actor").GetInt32() == 0)
        {
            expected.Add((hand, Code(e.GetProperty("pai").GetString()!), e.GetProperty("tsumogiri").GetBoolean()));
            if (TypeOf(source[j-1]) == "tsumo")
            {
                var action = i == 1 && j == 3 ? JsonSerializer.SerializeToElement(
                    new {type = "dahai", actor = 0, pai = "1p", tsumogiri = true}) : e;
                buffer.Append(Reaction(source[j-1], action, 10*j-1));
            }
        }
        buffer.Append(Row(e, 10*j));
        if (j % 40 == 39 || j == source.Length - 1)
        {
            File.AppendAllText(path, buffer.ToString());
            buffer.Clear();
            await session.Poll(default);
            Need(session.Finished == (j == source.Length-1), $"end {i} {j}");
        }
    }
    Need(session.Slot == i && session.Flow.Suggestion == null, $"slot {i}");
    await session.Poll(default);
    var game = PracticeJournal.Open(home, i)!;
    Need(game.Hands == hand && game.Format == format && game.Plays.Select(p =>
        (p.Hand,p.Played,p.Drawn)).SequenceEqual(expected), $"actual {i}");
    Need(game.Details?.Length == expected.Count && game.Rounds?.Length == hand &&
        game.Details.All(d => d.Tiles.Length is >= 2 and <= 14 && d.Dora.Length > 0 && d.DisplayMs == null) &&
        game.Rounds.All(r => r.EndScores != null && r.Result != "unknown"), "detailed archive");
    Need(game.Plays.Zip(game.Details!).All(pair =>
        (pair.First.Suggested == null) == (pair.Second.MissReason != null)), "reason coverage");
    if (i == 1) Need(game.Plays[0] is { Played: "5z", Drawn: false, Suggested: "1p", SuggestedDrawn: true },
        "different recommendation");
    Need(game.Plays.Skip(i == 1 ? 1 : 0).All(p => p.Suggested == null || p.Suggested == p.Played && p.SuggestedDrawn == p.Drawn), "mismatch");
    int matches = game.Plays.Count(p => p.Suggested != null);
    Need(matches > 0, $"unmatched {i}");
    matched += matches;
    games++; discards += expected.Count; hands += hand; events += source.Length;
}
Console.WriteLine($"games={games} hands={hands} events={events} discards={discards} matched={matched}");
Need(events == 13826 && hands == 140 && games == 20, "baseline");
var first = Events(1);
var begin = string.Concat(first.Take(3).Select((e,j) => Row(e,10*j)));
File.WriteAllText(path, "");
await using (var s = new Session(path, "east_only", home, clock))
{
    File.AppendAllText(path, begin);
    await s.Poll(default);
    Need(s.Flow.Active && s.Flow.Suggestion == null, "early");
    string answer = Reaction(first[2], first[3], 25);
    File.AppendAllText(path, answer[..^1]);
    await s.Poll(default);
    Need(s.Flow.Suggestion == null, "partial");
    File.AppendAllText(path, "\n");
    await s.Poll(default);
    Need(s.Flow.Suggestion?.Move.Tile?.Code == "5z", "reaction");
    Need(s.Responses == 1 && PracticeText.Screen(s, "east_only").Contains("手切 白"), "visible");
    clock.Now = TimeSpan.FromSeconds(6);
    await s.Poll(default);
    Need(s.Flow.Suggestion == null && !PracticeText.Screen(s, "east_only").Contains("手切 白"), "expired");
    File.AppendAllText(path, Row(first[3], 30));
    await s.Poll(default);
    Need(s.Flow.Plays.Single().Suggested == null, "expired retained");
}
foreach (var mode in new[] {"replace","truncate","damaged","lost"})
{
    File.WriteAllText(path, "");
    await using var s = new Session(path, "east_only", home, clock);
    File.AppendAllText(path, begin);
    await s.Poll(default);
    switch (mode)
    {
        case "replace": File.Move(path, path + ".old"); File.WriteAllText(path, begin); break;
        case "truncate": File.WriteAllText(path, ""); break;
        case "damaged": File.AppendAllText(path, "{broken\n"); break;
        case "lost": File.AppendAllText(path, Row(first[^1], 99)); break;
    }
    bool rejected = false;
    try { await s.Poll(default); }
    catch (InvalidDataException) { rejected = true; }
    Need(rejected && s.Slot == null, mode);
}
foreach (var bad in new[] { "inspector.jsonl", path + ".bak", Path.Combine(home, "inspector.jsonl") })
{
    bool denied = false;
    try { await using var unused = Tail.BindPractice(bad); }
    catch (ArgumentException) { denied = true; }
    Need(denied, "path");
}
Need(PracticeJournal.History(home).Select(i => i.Slot).SequenceEqual(Enumerable.Range(1,20).Reverse().Select(i => (long)i)), "history");
await StabilityChecks.Run(home, first);
await SetupChecks.Run(home, begin);
if (Environment.GetEnvironmentVariable("PRACTICE_OPERATIONS_TEST") is string cases)
    await OperationChecks.Run(home,cases);
if (Environment.GetEnvironmentVariable("PRACTICE_BETWEEN_TEST") is string between)
    await BetweenChecks.Run(home,between);
if (Environment.GetEnvironmentVariable("PRACTICE_RECOVERY_TEST") is string recovery)
    await RecoveryChecks.Run(home,recovery);
if (Environment.GetEnvironmentVariable("PRACTICE_BOARD_TEST") == "1")
    BoardChecks.Run(home,first);
Console.WriteLine("PASS practice");
sealed class Clock : IClock { public TimeSpan Now { get; set; } }
