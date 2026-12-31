using System.Collections.Immutable;
using System.Text.Json;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using MahjongCodex.Replay;

namespace MahjongCodex.App.UI;

// Accept only the caller's synthetic events stream. Annotations stay with the offline caller.
public sealed record ReplayIndex(ImmutableArray<HistoryEntry> Entries,
    ImmutableDictionary<(string MatchId, long Seq), HistoryKey> ByTrigger,
    ImmutableDictionary<HistoryKey, LegalActions> LegalByTurn)
{
    private static long generation;
    private sealed class ReplayClock : IClock { public TimeSpan Now { get; set; } }

    public static async Task<ReplayIndex> ReadAsync(string matchId, string format,
        IReadOnlyList<JsonElement> events, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (matchId.Length is < 1 or > 64 || matchId.Any(c => !char.IsAsciiDigit(c) &&
            !char.IsAsciiLetterLower(c) && c != '-') || events.Count < 4 ||
            events[0].GetProperty("type").GetString() != "start_game" ||
            events[0].GetProperty("id").GetInt32() != 0 ||
            events[^1].GetProperty("type").GetString() != "end_game")
            throw new ContractException("incomplete_record");

        var session = new TableSession(TableSourceKind.AkagiLog, Interlocked.Increment(ref generation));
        var clock = new ReplayClock();
        IEnumerable<WebRow> Rows()
        {
            long seq = 0;
            foreach (var e in events)
            {
                token.ThrowIfCancellationRequested();
                if (e.TryGetProperty("annotations", out _)) throw new ContractException("record_sidecar");
                clock.Now = TimeSpan.FromMilliseconds(++seq);
                yield return new(RowKind.MjaiEvent, 1, seq, clock.Now, true,
                    JsonSerializer.SerializeToElement(new { kind = "mjai_event", @event = e }));
            }
        }

        var entries = ImmutableArray.CreateBuilder<HistoryEntry>();
        var map = ImmutableDictionary.CreateBuilder<(string, long), HistoryKey>();
        var legal = ImmutableDictionary.CreateBuilder<HistoryKey, LegalActions>();
        int hand = 0, turn = 0;
        TableSnapshot? pending = null;
        await using var source = new Simulation(Rows(), session, matchId, format, clock);
        await foreach (var snapshot in source.ReadAsync(token))
        {
            if (events[(int)snapshot.Sequence - 1].GetProperty("type").GetString() == "start_kyoku")
            {
                hand++;
                turn = 0;
                pending = null;
            }
            // Only the next verified extension of the same hand's prefix can prove actual play.
            if (pending != null && snapshot.Prefix.Length > pending.Prefix.Length)
            {
                var action = snapshot.Prefix[pending.Prefix.Length];
                if (action.Actor == pending.State!.Self && action.Move is { } move &&
                    snapshot.Prefix.Take(pending.Prefix.Length).SequenceEqual(pending.Prefix))
                {
                    var played = pending.Legal!.Actions.SingleOrDefault(a => a.Kind == move.Kind &&
                        a.Move.Tile == move.Tile && a.Move.Tsumogiri == move.Tsumogiri &&
                        a.Move.Target == move.Target && a.Move.Consumed.Select(t => t.Code).Order(StringComparer.Ordinal)
                            .SequenceEqual(move.Consumed.Select(t => t.Code).Order(StringComparer.Ordinal)));
                    entries[^1] = entries[^1] with { Played = played };
                }
                pending = null;
            }
            if (snapshot.Key == null || !snapshot.IsCurrent(snapshot.Key, clock, token)) continue;
            var key = new HistoryKey(session.Generation, hand.ToString(System.Globalization.CultureInfo.InvariantCulture), ++turn);
            map.Add((matchId, snapshot.Sequence), key);
            legal.Add(key, snapshot.Legal!);
            entries.Add(new(key, session.Source, snapshot.State));
            pending = snapshot;
        }
        return new(entries.ToImmutable(), map.ToImmutable(), legal.ToImmutable());
    }
}
