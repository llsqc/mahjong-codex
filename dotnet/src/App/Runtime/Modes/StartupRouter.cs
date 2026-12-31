namespace MahjongCodex.App.Runtime.Modes;

public enum StartupMode { Playback, Assistant, SyntheticLog, Unavailable, InvalidArguments }

public static class StartupRouter
{
    // The optional entry opens the synthetic selector. Neither arguments nor
    // saved preferences can select a directory, a candidate or a real adapter.
    public static async Task<StartupMode> RunAsync(string root, string[] args,
        Func<string, CancellationToken, Task> playback, Func<Task> assistant,
        Func<CancellationToken, Task>? synthetic, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (args is ["--synthetic-log"])
        {
            if (synthetic is null) return StartupMode.Unavailable;
            await synthetic(token);
            return StartupMode.SyntheticLog;
        }
        if (args.Length != 0) return StartupMode.InvalidArguments;

        // Preserve R2's portable missing-library failure and unpackaged fallback.
        if (StartupPolicy.DemoDirectory(root) is { } directory)
        {
            await playback(directory, token);
            return StartupMode.Playback;
        }
        await assistant();
        return StartupMode.Assistant;
    }
}
