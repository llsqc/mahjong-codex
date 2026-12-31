using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Replay;

int generation = 0;
while (Console.ReadLine() is string line)
{
    int count = 0;
    var decisions = new List<int>();
    try
    {
        using var doc = JsonDocument.Parse(line);
        var record = doc.RootElement;
        var clock = new ManualClock();
        var session = new TableSession(TableSourceKind.AkagiLog, ++generation);
        var events = record.GetProperty("events");
        IEnumerable<WebRow> Rows()
        {
            int seq = 0;
            foreach (var e in events.EnumerateArray())
            {
                clock.Now = TimeSpan.FromMilliseconds(++seq);
                yield return new WebRow(RowKind.MjaiEvent, 1, seq, clock.Now, true,
                    JsonSerializer.SerializeToElement(new { kind = "mjai_event", @event = e }));
            }
        }
        await using var simulation = new Simulation(Rows(), session,
            record.GetProperty("match_id").GetString()!, record.GetProperty("format").GetString()!, clock);
        await foreach (var turn in simulation.ReadAsync(CancellationToken.None))
        {
            if (turn.Sequence != ++count || turn.Session != session) throw new InvalidDataException();
            if (turn.Legal is { Complete: true, Actions.Length: > 0 }) decisions.Add(count);
        }
        if (count != events.GetArrayLength()) throw new InvalidDataException();
        Console.WriteLine(JsonSerializer.Serialize(new { count, decisions }));
    }
    catch (Exception ex)
    {
        Console.WriteLine(JsonSerializer.Serialize(new { count, error = ex.GetType().Name }));
    }
}

sealed class ManualClock : IClock
{
    public TimeSpan Now { get; set; }
}
