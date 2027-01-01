using MahjongCodex.Domain;
using MahjongCodex.Replay;
using MahjongCodex.WebFlow;
using MahjongCodex.WebStream;

namespace MahjongCodex.Practice;

// The host consumes at most one new game. Never change files, infer a missed event or request advice.
public sealed class Session(string path, string format, string home, IClock clock) : IAsyncDisposable
{
    readonly Tail tail = Tail.BindPractice(path);
    public PracticeFlow Flow { get; } = new(format, clock);
    public long? Slot { get; private set; }
    public long Responses { get; private set; }
    public long Rows { get; private set; }
    public bool Finished { get; private set; }

    public async Task Poll(CancellationToken token)
    {
        if (Finished) return;
        var batch = await tail.PollAsync(clock.Now, token);
        foreach (var row in batch)
        {
            Rows++;
            if (row.Kind == RowKind.BotReaction) Responses++;
            if (row.Kind == RowKind.Reset) throw new InvalidDataException("source_reset");
            bool started = Flow.Active;
            bool start = row.Kind == RowKind.MjaiEvent &&
                row.Data.GetProperty("event").GetProperty("type").GetString() == "start_game";
            Flow.Feed(row);
            if (Flow.Completed)
            {
                Finished = true;
                if (Flow.Plays.Count > 0)
                {
                    var game = new PracticeGame(format, Flow.Hands, Flow.Plays.Select(p =>
                        new PracticeDiscard(p.Hand, p.Seq, p.Played, p.Drawn, p.Suggested, p.SuggestedDrawn)).ToArray());
                    token.ThrowIfCancellationRequested();
                    Slot = PracticeJournal.Save(home, game);
                }
                return;
            }
            if ((started || start) && !Flow.Active) throw new InvalidDataException("sync_lost");
        }
    }

    public ValueTask DisposeAsync() => tail.DisposeAsync();
}
