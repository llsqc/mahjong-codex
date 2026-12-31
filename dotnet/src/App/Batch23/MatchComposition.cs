using System.IO;
using MahjongCodex.App.Demo;
using MahjongCodex.App.IntegratedDemo;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Scoring;
using MahjongCodex.App.Runtime.Composition;
using MahjongCodex.Domain;
using MahjongCodex.Replay;
using MahjongCodex.WebStream;

namespace MahjongCodex.App.Batch23;

/// <summary>Bind the portable, offline-only event source to the verified replay library.</summary>
public static class MatchComposition
{
    // Share the desktop's legal-action checks. A missing annotation is never inferred from play.
    public static HistoryEntry[] ReviewHand(DemoHand hand)
    {
        var rules = new Rules();
        return hand.Turns.Select(t => DemoEvidence.Read(t, rules).Entry).ToArray();
    }

    public static void Configure(string root)
    {
        string home = Path.GetFullPath(root);
        MatchBridge.Start = match => new Run(home, match);
        MatchBridge.LastCompleted = matches => MatchJournal.Load(home,
            (id, format, count, sequences, scores) =>
                matches.Any(m => m.Id == id && m.Format == format && m.EventCount == count &&
                    m.FinalScores.SequenceEqual(scores) &&
                    m.Hands.SelectMany(h => h.Turns).Select(t => t.Seq).SequenceEqual(sequences)));
    }

    private sealed class Run : IMatchRun
    {
        private readonly DemoMatch match;
        private readonly string home;
        private readonly MatchCursor cursor;
        private readonly CancellationTokenSource stop = new();
        private readonly List<long> visited = [];
        private int handIndex, turnIndex;
        private bool closed;
        public bool Saved { get; private set; }

        internal Run(string home, DemoMatch match)
        {
            this.home = home;
            this.match = match;
            var clock = new MonotonicClock(TimeProvider.System);
            var rows = FrozenRows.Read(Path.Combine(home, "demo-v1"), match.Id, clock, stop.Token);
            cursor = new MatchCursor(rows, match.Id, match.Format, clock);
        }

        public bool Next(out int hand, out int turn)
        {
            hand = turn = -1;
            if (closed) return false;
            try
            {
                if (cursor.Next(out var seq))
                {
                    if (handIndex >= match.Hands.Length ||
                        match.Hands[handIndex].Turns[turnIndex].Seq != seq ||
                        (visited.Count > 0 && seq <= visited[^1]))
                        throw new InvalidDataException("离线事件与牌谱巡目不一致");
                    hand = handIndex;
                    turn = turnIndex;
                    visited.Add(seq);
                    if (++turnIndex == match.Hands[handIndex].Turns.Length)
                    {
                        handIndex++;
                        turnIndex = 0;
                    }
                    return true;
                }

                if (cursor.EventCount != match.EventCount || handIndex != match.Hands.Length ||
                    turnIndex != 0 || visited.Count == 0)
                    throw new InvalidDataException("离线对局尚未完整结束");
                Dispose();
                try
                {
                    MatchJournal.Save(home, match.Id, match.Format, match.EventCount, visited, match.FinalScores);
                    Saved = true;
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    // The completed in-memory replay is still usable on a read-only drive.
                    Saved = false;
                }
                return false;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            try { stop.Cancel(); }
            finally
            {
                try { cursor.Dispose(); }
                finally { stop.Dispose(); }
            }
        }
    }
}
