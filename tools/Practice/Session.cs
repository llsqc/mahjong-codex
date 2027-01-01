using MahjongCodex.Domain;
using MahjongCodex.Replay;
using MahjongCodex.WebFlow;
using MahjongCodex.WebStream;
using MahjongCodex.WebStream.Discovery;

namespace MahjongCodex.Practice;

// The host consumes at most one new game. Never change files, infer a missed event or request advice.
public sealed class Session : IAsyncDisposable
{
    readonly Tail tail;
    readonly string format, home;
    readonly IClock clock;

    public Session(string path, string format, string home, IClock clock)
        : this(() => Tail.BindPractice(path), format, home, clock) { }

    public Session(PracticeSource source, string format, string home, IClock clock)
        : this(source.Open, format, home, clock) { }

    private Session(Func<Tail> open, string format, string home, IClock clock)
    {
        this.format = format;
        this.home = home;
        this.clock = clock;
        Flow = new(format, clock);
        tail = open();
    }
    public PracticeFlow Flow { get; }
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
