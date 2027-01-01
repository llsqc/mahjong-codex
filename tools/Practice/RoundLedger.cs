using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Replay;
using MahjongCodex.WebFlow;

namespace MahjongCodex.Practice;

// Only consume accepted transitions. Never infer settlement from the winning tile or sum shared ron deltas.
internal sealed class RoundLedger
{
    readonly List<PracticeRound> rounds = [];
    readonly List<PracticeDetail> details = [];
    readonly List<PracticeDiscard> discards = [];
    int self;
    int[]? previousDelta;
    bool multiple;

    static int[]? Four(JsonElement e, string name) =>
        e.TryGetProperty(name, out var a) ? a.EnumerateArray().Select(x => x.GetInt32()).ToArray() : null;

    public void Accepted(JsonElement e, long seq, PracticeFlow flow, State? before)
    {
        switch (e.GetProperty("type").GetString())
        {
            case "start_game":
                self = e.GetProperty("id").GetInt32();
                break;
            case "start_kyoku":
                var scores = Four(e, "scores")!;
                if (rounds.Count > 0) rounds[^1] = rounds[^1] with { EndScores = scores };
                rounds.Add(new(e.GetProperty("bakaze").GetString()!, e.GetProperty("kyoku").GetInt32(),
                    e.GetProperty("honba").GetInt32(), scores, null, "unknown"));
                previousDelta = null;
                multiple = false;
                break;
            case "dahai" when e.GetProperty("actor").GetInt32() == self:
                var play = flow.Plays[^1];
                var evidence = flow.Evidence[^1];
                discards.Add(new(play.Hand, seq, play.Played, play.Drawn, evidence.Suggested, evidence.SuggestedDrawn));
                var tiles = before != null && !before.Hand.Contains(null)
                    ? before.Hand.Select(t => t!.Code).ToArray() : [];
                details.Add(new(evidence.Kind, evidence.MatchMs, evidence.Expired, evidence.DisplayMs,
                    evidence.ThinkMs, tiles, before?.Draw?.Code,
                    before?.DoraIndicators.OfType<Tile>().Select(t => t.Code).ToArray() ?? []) { MissReason = evidence.MissReason });
                break;
            case "hora":
            case "ryukyoku":
                var round = rounds[^1];
                string outcome = e.GetProperty("type").GetString() == "ryukyoku" ? "draw" :
                    e.GetProperty("actor").GetInt32() == self || round.Result == "win" ? "win" :
                    e.GetProperty("target").GetInt32() == self ? "deal_in" : "other";
                var delta = Four(e, "deltas");
                int[]? end = Four(e, "scores");
                if (end == null && delta != null && before != null && before.Scores.All(v => v.HasValue))
                {
                    if (round.Result == "unknown")
                        end = before.Scores.Zip(delta, (v, d) => checked(v!.Value + d)).ToArray();
                    else if (!multiple && previousDelta != null && previousDelta.SequenceEqual(delta))
                        end = round.EndScores;
                }
                multiple |= round.Result != "unknown" && (previousDelta == null || delta == null || !previousDelta.SequenceEqual(delta));
                previousDelta = delta;
                rounds[^1] = round with { Result = outcome, EndScores = end };
                break;
            case "end_game" when Four(e, "scores") is { } final:
                rounds[^1] = rounds[^1] with { EndScores = final };
                break;
        }
    }

    public PracticeGame Finish(string format, PracticeFlow flow, int recoveries)
    {
        if (!flow.Completed || rounds.Count != flow.Hands || flow.Plays.Count != discards.Count)
            throw new InvalidDataException("incomplete_ledger");
        return new(format, rounds.Count, [.. discards])
        {
            Self = self, Recoveries = recoveries, Rounds = [.. rounds], Details = [.. details]
        };
    }
}
