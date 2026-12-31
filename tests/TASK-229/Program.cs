using System.Text.Json;
using MahjongCodex.App.Demo;
using MahjongCodex.App.Runtime.Composition;
using MahjongCodex.Domain;

static void Check(bool valid, string name)
{
    if (!valid) throw new Exception(name);
}

static WebRow Row(JsonElement e, long seq) =>
    new(RowKind.MjaiEvent, 1, seq, TimeSpan.Zero, true,
        JsonSerializer.SerializeToElement(new { kind = "mjai_event", @event = e }));

WebRow[] Rows(DemoMatch match)
{
    using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(args.Single(), match.Id + ".json")));
    return doc.RootElement.GetProperty("events").EnumerateArray().Select((e, i) => Row(e, i + 1)).ToArray();
}

var matches = await DemoLibrary.LoadAsync(args.Single(), CancellationToken.None);
Check(matches.Length == 20, "library size");
var clock = new TestClock();
int decisions = 0;
foreach (var match in matches)
{
    var probe = new Probe(Rows(match));
    using var cursor = new MatchCursor(probe.Read(), match.Id, match.Format, clock);
    Check(cursor.EventCount == 0 && probe.ReadCount == 0, "constructor prefetch");
    var turns = match.Hands.SelectMany(h => h.Turns).ToArray();
    foreach (var turn in turns)
    {
        Check(cursor.Next(out long seq) && seq == turn.Seq &&
            cursor.EventCount == seq && probe.ReadCount == seq && probe.Released == 0,
            $"{match.Id}: expected {turn.Seq}, got {seq} after {probe.ReadCount} reads");
        decisions++;
    }
    Check(!cursor.Next(out var end) && end == 0 && cursor.EventCount == match.EventCount &&
        probe.ReadCount == match.EventCount && probe.Released == 1 && !cursor.Next(out _), "end");
    Console.WriteLine($"{match.Id} {match.Format} {match.EventCount} events {turns.Length} turns");
}
Console.WriteLine($"PASS {matches.Length} matches, {matches.Sum(m => m.EventCount)} events, {decisions} decisions");

var demo = matches[0];
var rows = Rows(demo);
MatchCursor Open(IEnumerable<WebRow> input) => new(input, demo.Id, demo.Format, clock);

void Reject(string code, string name, IEnumerable<WebRow> invalid)
{
    var probe = new Probe(invalid);
    using var cursor = Open(probe.Read());
    try
    {
        while (cursor.Next(out _)) { }
        throw new Exception($"accepted {name}");
    }
    catch (ContractException ex)
    {
        Check(ex.Code == code && probe.Released == 1, $"{name}: expected {code}, got {ex.Code}");
        Console.WriteLine($"Rejected {name}: {ex.Code}");
    }
    try { cursor.Next(out _); throw new Exception($"resumed {name}"); }
    catch (ContractException ex) when (ex.Code == "desynchronized") { }
}

Reject("incomplete_record", "empty", []);
Reject("replay_order", "first seq", [rows[0] with { Seq = 2 }]);
Reject("replay_order", "duplicate", [rows[0], rows[0]]);
Reject("replay_order", "gap", [rows[0], rows[2]]);
Reject("web_state_invalid", "epoch", [rows[0], rows[1] with { Epoch = 2 }]);
Reject("incomplete_record", "seat", [Row(JsonSerializer.SerializeToElement(new { type = "start_game", id = 1 }), 1)]);
Reject("record_sidecar", "notes", [Row(JsonSerializer.SerializeToElement(new { type = "start_game", id = 0, annotations = 1 }), 1)]);
Reject("incomplete_record", "truncated", rows[..^1]);
Reject("web_state_invalid", "early end", [rows[0], rows[1], rows[^1] with { Seq = 3 }]);
Reject("trailing_record", "trailing", rows.Append(rows[0] with { Seq = rows.Length + 1 }));
Reject("trailing_record", "duplicate end", rows.Append(rows[^1] with { Seq = rows.Length + 1 }));
Reject("replay_clock", "future", [rows[0] with { Seen = TimeSpan.FromSeconds(1) }]);
clock.Now = TimeSpan.FromSeconds(5);
Reject("replay_order", "time regression", [rows[0] with { Seen = clock.Now }, rows[1]]);
using (var expired = Open(rows))
    Check(!expired.Next(out _) && expired.EventCount == rows.Length, "expired decisions");

clock.Now = TimeSpan.Zero;
var stop = new Probe(rows);
var paused = Open(stop.Read());
Check(paused.Next(out long first) && first == stop.ReadCount, "pause");
paused.Dispose();
paused.Dispose();
Check(stop.Released == 1 && stop.ReadCount == first, "release at pause");
try { paused.Next(out _); throw new Exception("resumed disposed"); }
catch (ObjectDisposedException) { }

IEnumerable<WebRow> Cancel()
{
    yield return rows[0];
    throw new OperationCanceledException();
}
var cancellation = new Probe(Cancel());
using var cancelled = Open(cancellation.Read());
try { cancelled.Next(out _); throw new Exception("ignored cancellation"); }
catch (OperationCanceledException) { Check(cancellation.Released == 1, "cancel release"); }
Console.WriteLine("PASS rejection, deadline, disposal and cancellation checks");

sealed class TestClock : IClock
{
    public TimeSpan Now { get; set; }
}

sealed class Probe(IEnumerable<WebRow> input)
{
    public int ReadCount { get; private set; }
    public int Released { get; private set; }
    public IEnumerable<WebRow> Read()
    {
        try
        {
            foreach (var row in input)
            {
                ReadCount++;
                yield return row;
            }
        }
        finally { Released++; }
    }
}
