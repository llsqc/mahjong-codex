using MahjongCodex.Domain;
using MahjongCodex.Replay;
using MahjongCodex.WebStream;

namespace MahjongCodex.Practice;

public sealed partial class Session
{
    sealed class ArchiveClock : IClock
    {
        public TimeSpan Now { get; set; }
    }

    // No tail, screen, writer or return of a live Session. A virtual timeline is local to the replay.
    // Count games only after end_game. Repeated start_game is never a shortcut into the last hand.
    public static PracticeGame Rebuild(string path, string format, int number, CancellationToken token) =>
        Decode(path,format,number,token).Game;

    public static (long Slot, bool Recovered) Archive(string home, string path, string format,
        int number, CancellationToken token)
    {
        var (id,game) = Decode(path,format,number,token);
        using var lease = new GameLease(id);
        token.ThrowIfCancellationRequested();
        if (PracticeJournal.OpenCheckpoint(home,id) != null)
            return (PracticeJournal.SaveRecovered(home,id,game),true);
        if (PracticeJournal.FindRecovery(home,id,game) is long slot) return (slot,true);
        return (PracticeJournal.SaveRebuilt(home,game),false);
    }

    static (Guid Key, PracticeGame Game) Decode(string path, string format, int number, CancellationToken token)
    {
        Guid id = Guid.Empty;
        if (number < 1 || format is not ("east_only" or "hanchan")) throw new ArgumentException();
        var clock = new ArchiveClock();
        var replay = new Session((Func<Tail>?)null, format, "", clock);
        long? origin = null;
        int game = 1;
        bool started = false, inHand = false;
        foreach (var item in PracticeArchive.Read(path, token))
        {
            token.ThrowIfCancellationRequested();
            string? kind = item.Kind == RowKind.MjaiEvent ?
                item.Data.GetProperty("event").GetProperty("type").GetString() : null;
            if (!started && kind != "start_game") continue;
            started = true;
            if (game < number)
            {
                if (kind == "end_game") { game++; started = false; }
                continue;
            }

            if (id == Guid.Empty) id = item.GameKey;
            long stamp = item.Data.GetProperty("ts_ms").GetInt64();
            origin ??= stamp;
            long elapsed = stamp - origin.Value;
            if (elapsed is < -1000 or > 86400000) throw new InvalidDataException("archive_clock");
            if (elapsed > clock.Now.TotalMilliseconds) clock.Now = TimeSpan.FromMilliseconds(elapsed);
            // Reproduce arrival order with the same gates as a fresh test stream.
            replay.Apply(new(item.Kind, 1, replay.Rows+1, clock.Now, true, item.Data));
            if (kind == "start_kyoku") inHand = true;
            if (kind == "end_kyoku") inHand = false;
            if (!replay.Flow.Completed) continue;
            if (inHand || replay.operations.Count == 0 || replay.Flow.Hands == 0)
                throw new InvalidDataException("incomplete_game");
            var gameData = replay.Snapshot();
            if (gameData.Rounds!.Any(r => r.Result == "unknown"))
                throw new InvalidDataException("missing_result");
            if (id == Guid.Empty) throw new InvalidDataException("missing_source");
            return (id,gameData);
        }
        throw new InvalidDataException("missing_end_game");
    }
}
