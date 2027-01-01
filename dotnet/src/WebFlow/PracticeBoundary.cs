using System.Text.Json;
using MahjongCodex.Domain;

namespace MahjongCodex.WebFlow;

/// <summary>One ordered live source. Remember only MJAI events accepted by the downstream tracker.</summary>
public sealed class PracticeBoundary
{
    private readonly List<JsonElement> prefix = [];
    private int hand = -1, fullCursor = -1, handCursor = -1;
    private bool priorOrphans, partial, needTrigger, failed;
    private long supplied, forwarded, epoch;
    private TimeSpan seen;
    private long? replyFloor;
    public int Recoveries { get; private set; }
    private bool Replaying => fullCursor >= 0 || handCursor >= 0;
    public bool Muted => failed || Replaying || partial || needTrigger;

    private InvalidDataException Reject(string reason)
    {
        failed = true;
        return new InvalidDataException(reason);
    }

    public bool Forward(WebRow input, out WebRow row)
    {
        row = input;
        if (failed || input.Kind is not (RowKind.MjaiEvent or RowKind.BotReaction) ||
            !input.Live || input.Seq != ++supplied || supplied > 100000 ||
            input.Epoch <= 0 || epoch != 0 && epoch != input.Epoch || input.Seen < seen)
            throw Reject("source_reset");
        epoch = input.Epoch;
        seen = input.Seen;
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
                if (Replaying) throw Reject("nested_replay");
                if (prefix.Count > 0)
                {
                    if (!JsonElement.DeepEquals(prefix[0], e)) throw Reject("divergent_prefix");
                    fullCursor = 1;
                    handCursor = hand > 1 ? hand : -1;
                    if (prefix.Count == 1) Recovered();
                    return false;
                }
                if (priorOrphans)
                {
                    partial = true;
                    Recoveries++;
                }
            }
            if (Replaying)
            {
                fullCursor = Advance(fullCursor, e);
                handCursor = Advance(handCursor, e);
                if (!Replaying) throw Reject("divergent_prefix");
                // A short match may itself be the beginning of the full replay.
                // Never let its unverified suffix escape into live play.
                if (handCursor == prefix.Count && fullCursor >= 0) handCursor = -1;
                if (fullCursor == prefix.Count || handCursor == prefix.Count) Recovered();
                return false;
            }
            if (partial && kind == "end_kyoku") { partial = false; needTrigger = true; }
            if (!partial && needTrigger && IsTrigger(kind, e))
            {
                replyFloor = input.Data.GetProperty("ts_ms").GetInt64();
                needTrigger = false;
            }
        }
        row = input with { Seq = ++forwarded };
        return true;
    }

    private bool IsTrigger(string? kind, JsonElement e) => kind switch
    {
        "tsumo" or "chi" or "pon" => e.GetProperty("actor").GetInt32() == prefix[0].GetProperty("id").GetInt32(),
        "dahai" or "ankan" or "kakan" => e.GetProperty("actor").GetInt32() != prefix[0].GetProperty("id").GetInt32(),
        _ => false
    };

    private int Advance(int cursor, JsonElement e) =>
        cursor >= 0 && JsonElement.DeepEquals(prefix[cursor], e) ? cursor + 1 : -1;

    private void Recovered()
    {
        fullCursor = handCursor = -1;
        needTrigger = true;
        Recoveries++;
    }

    public void Remember(JsonElement e)
    {
        if (failed || Replaying) throw Reject("source_reset");
        switch (e.GetProperty("type").GetString())
        {
            case "start_kyoku": hand = prefix.Count; break;
            case "end_kyoku" or "end_game": hand = -1; break;
        }
        prefix.Add(e.Clone());
    }
}
