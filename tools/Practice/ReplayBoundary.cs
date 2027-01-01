using System.Text.Json;
using MahjongCodex.Domain;

namespace MahjongCodex.Practice;

// Match only the sanitized MJAI event, never volatile log timestamps, identity data or reactions.
internal sealed class ReplayBoundary
{
    readonly List<JsonElement> prefix = [];
    int cursor = -1;
    bool priorOrphans, partial, needTrigger;
    long supplied, forwarded;
    long? replyFloor;
    public int Recoveries { get; private set; }
    public bool Muted => cursor >= 0 || partial || needTrigger;

    public bool Forward(WebRow input, out WebRow row)
    {
        row = input;
        if (input.Kind == RowKind.Reset || !input.Live || input.Seq != ++supplied || supplied > 100000)
            throw new InvalidDataException("source_reset");

        if (input.Kind == RowKind.BotReaction)
        {
            if (prefix.Count == 0 || Muted || replyFloor is long floor &&
                input.Data.GetProperty("ts_ms").GetInt64() < floor) return false;
        }
        else
        {
            var e = input.Data.GetProperty("event");
            var kind = e.GetProperty("type").GetString();
            if (prefix.Count == 0 && kind != "start_game")
            {
                priorOrphans = kind != "end_game";
                return false;
            }
            if (kind == "start_game")
            {
                if (prefix.Count > 0)
                {
                    if (cursor >= 0) throw new InvalidDataException("nested_replay");
                    cursor = 0;
                }
                else if (priorOrphans)
                {
                    // An unknown pre-connection fragment cannot prove where the replay ends.
                    partial = true;
                    Recoveries++;
                }
            }
            if (cursor >= 0)
            {
                if (!JsonElement.DeepEquals(prefix[cursor], e)) throw new InvalidDataException("divergent_prefix");
                if (++cursor == prefix.Count)
                {
                    cursor = -1;
                    needTrigger = true;
                    Recoveries++;
                }
                return false;
            }
            if (partial && kind == "end_kyoku") { partial = false; needTrigger = true; }
            if (needTrigger && (kind == "start_kyoku" ||
                kind is "tsumo" or "chi" or "pon" && e.GetProperty("actor").GetInt32() == prefix[0].GetProperty("id").GetInt32()))
            {
                needTrigger = false;
                replyFloor = input.Data.GetProperty("ts_ms").GetInt64();
            }
        }
        row = input with { Seq = ++forwarded };
        return true;
    }

    public void Remember(JsonElement e) => prefix.Add(e);
}
