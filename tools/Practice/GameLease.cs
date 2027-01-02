namespace MahjongCodex.Practice;

// Exclude concurrent live capture and recovery on the same selected game.
// The OS releases the last handle even if the process dies.
internal sealed class GameLease : IDisposable
{
    readonly EventWaitHandle handle;
    public GameLease(Guid id)
    {
        handle = new EventWaitHandle(false,EventResetMode.ManualReset,
            @"Local\MahjongCodex.practice." + id.ToString("N"),out bool created);
        if (created) return;
        handle.Dispose();
        throw new IOException("game_in_use");
    }
    public void Dispose() => handle.Dispose();
}
