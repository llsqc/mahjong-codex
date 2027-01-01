namespace MahjongCodex.Replay;

public static partial class PracticeJournal
{
    private static void CheckSources(PracticeGame game)
    {
        var ops = game.Operations ?? [];
        Require(game.LivePlays is >= 0 && game.LivePlays <= game.Plays.Length &&
            game.LiveOperations is >= 0 && game.LiveOperations <= ops.Length &&
            game.Rounds!.All(r => r.Result != "unknown") &&
            game.Details!.Skip(game.LivePlays.Value).All(d => d.DisplayMs == null) &&
            ops.Skip(game.LiveOperations.Value).All(o => o is { DisplayMs: null }));
    }

    private static PracticeGame Merge(PracticeGame live, PracticeGame full)
    {
        // V1 has no round or hand evidence. Never infer a common source from discards alone.
        if (live.Rounds == null || live.Details == null || full.Rounds == null || full.Details == null)
            throw new InvalidDataException("missing_prefix_evidence");
        Require(live.Self == full.Self && live.Format == full.Format && live.Hands <= full.Hands &&
            live.Plays.Length <= full.Plays.Length);
        for (int i = 0; i < live.Hands; i++)
        {
            var a = live.Rounds[i];
            var b = full.Rounds[i];
            Require(a.Wind == b.Wind && a.Number == b.Number && a.Honba == b.Honba &&
                a.Scores.SequenceEqual(b.Scores) &&
                (a.Result == b.Result || i == live.Hands - 1 && a.Result == "unknown") &&
                (a.EndScores == null || b.EndScores != null && a.EndScores.SequenceEqual(b.EndScores)));
        }

        for (int i = 0; i < live.Plays.Length; i++)
        {
            var a = live.Plays[i];
            var b = full.Plays[i];
            var d = live.Details[i];
            var x = full.Details[i];
            Require(a.Hand == b.Hand && a.Seq == b.Seq && a.Played == b.Played && a.Drawn == b.Drawn &&
                d.Kind == x.Kind && d.Draw == x.Draw && d.Tiles.SequenceEqual(x.Tiles) && d.Dora.SequenceEqual(x.Dora));
            full.Plays[i] = a;
            full.Details[i] = d;
        }
        var saved = live.Operations ?? [];
        long lastPlay = live.Plays.LastOrDefault()?.Seq ?? 0;
        long lastOperation = saved.Select(o => o.EndSeq).DefaultIfEmpty().Max();
        bool settled = live.Rounds[^1].Result != "unknown";
        for (int i = live.Plays.Length; i < full.Plays.Length; i++)
        {
            Require(full.Plays[i].Hand >= live.Hands && (!settled || full.Plays[i].Hand > live.Hands)
                && full.Plays[i].Seq > lastOperation);
            full.Details[i] = full.Details[i] with { DisplayMs = null };
        }

        var ops = full.Operations ?? [];
        Require(saved.Length <= ops.Length);
        int closed = saved.Length;
        for (int i = 0; i < saved.Length; i++)
        {
            var a = saved[i];
            var b = ops[i];
            bool pending = i == saved.Length - 1 && a.Hand == live.Hands &&
                a is { Scope: not "result", Actual: null, Outcome: "unknown" };
            Require(a.Hand == b.Hand && a.Seq == b.Seq && a.Actor == b.Actor &&
                a.Trigger == b.Trigger && a.Tile == b.Tile && a.Scope == b.Scope &&
                a.Choices.Order(StringComparer.Ordinal).SequenceEqual(b.Choices.Order(StringComparer.Ordinal)));
            if (pending)
            {
                Require(a.EndSeq <= b.EndSeq);
                closed--;
                continue;
            }
            Require(a.EndSeq == b.EndSeq && a.Outcome == b.Outcome && a.Actual == b.Actual);
            ops[i] = a;
        }
        for (int i = closed; i < ops.Length; i++)
        {
            var op = ops[i];
            Require(op.Hand >= live.Hands);
            if (i >= saved.Length)
            {
                // A chi/pon can close the preceding response and open a new discard window
                // on the very same input. No new opportunity may precede the checkpoint.
                bool afterCall = op.Trigger is "chi" or "pon" && saved.Length > 0 &&
                    saved[^1].EndSeq == op.Seq && saved[^1].Hand == op.Hand &&
                    saved[^1].Actual?.StartsWith(op.Trigger + ":", StringComparison.Ordinal) == true;
                Require(op.Seq > lastPlay && (op.Seq > lastOperation || afterCall));
                Require(!settled || op.Hand > live.Hands || op.Trigger is "hora" or "ryukyoku");
            }
            ops[i] = ops[i] with { DisplayMs = null };
        }
        var game = full with
        {
            LivePlays = live.Plays.Length, LiveOperations = closed,
            Recoveries = Math.Max(live.Recoveries, full.Recoveries)
        };
        Check(game);
        CheckEvidence(game);
        CheckSources(game);
        return game;
    }
}
