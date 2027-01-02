using System.Collections.Immutable;
using MahjongCodex.App.Demo;

namespace MahjongCodex.App.Batch23;

// Only the composition root supplies a factory. No network or external source selector.
public interface IMatchRun : IDisposable
{
    // Returns true at the next verified decision. On false end_game has been consumed.
    bool Next(out int hand, out int turn);
    bool Saved { get; }
}

public static class MatchBridge
{
    public static Func<DemoMatch, IMatchRun>? Start { get; set; }
    // Check the last completed local record against the pinned library. Null if none.
    public static Func<ImmutableArray<DemoMatch>, string?>? LastCompleted { get; set; }
}
