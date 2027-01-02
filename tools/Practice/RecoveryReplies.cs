using System.Text.Json;
using MahjongCodex.Domain;

namespace MahjongCodex.Practice;

// Quarantine responses during replay. Never publish from this buffer: the normal
// matcher must first open a legal, fresh window for an identical unseen event.
internal sealed class RecoveryReplies
{
    readonly HashSet<string> hand = new(StringComparer.Ordinal);
    readonly HashSet<string> replayed = new(StringComparer.Ordinal);
    readonly List<WebRow> pending = [];
    bool collecting, overflow;
    long restart;
    int lines;

    static string Type(JsonElement e) => e.GetProperty("type").GetString()!;
    static long Stamp(WebRow r) => r.Data.GetProperty("ts_ms").GetInt64();
    static bool Trigger(JsonElement e) => Type(e) is "tsumo" or "dahai";

    void Clear()
    {
        collecting = overflow = false;
        pending.Clear();
        replayed.Clear();
        lines = 0;
    }

    public void Ignored(WebRow row, bool active)
    {
        if (!active) return;
        if (row.Kind == RowKind.MjaiEvent)
        {
            var e = row.Data.GetProperty("event");
            if (Type(e) == "start_game")
            {
                Clear();
                collecting = true;
                restart = Stamp(row);
            }
            else if (collecting && Trigger(e)) replayed.Add(e.GetRawText());
            return;
        }
        if (!collecting || row.Kind != RowKind.BotReaction || !row.Live || Stamp(row) < restart) return;
        if (pending.Count == 32) { overflow = true; return; }
        if (Trigger(row.Data.GetProperty("trigger"))) pending.Add(row);
    }

    public WebRow? Candidate(WebRow row, bool newHand, bool muted)
    {
        if (row.Kind != RowKind.MjaiEvent) { Clear(); return null; }
        var e = row.Data.GetProperty("event");
        string type = Type(e);
        if (type == "start_kyoku")
        {
            hand.Clear();
            if (!newHand) Clear();
            return null;
        }
        bool fresh = Trigger(e) && hand.Add(e.GetRawText());
        if (!collecting) return null;
        if (++lines > 8 || overflow || !Trigger(e)) { Clear(); return null; }
        if (!fresh || muted || replayed.Contains(e.GetRawText())) return null;
        WebRow? single = null;
        foreach (var reply in pending)
        {
            if (!JsonElement.DeepEquals(reply.Data.GetProperty("trigger"),e)) continue;
            if (single != null) { Clear(); return null; }
            single = reply;
        }
        if (single != null) Clear();
        return single;
    }

    public void After(WebRow row, TableSnapshot? snapshot)
    {
        if (!collecting || row.Kind != RowKind.MjaiEvent) return;
        var e = row.Data.GetProperty("event");
        if (Type(e) == "tsumo" &&
            e.GetProperty("actor").GetInt32() == snapshot?.State?.Self) Clear();
    }
}
