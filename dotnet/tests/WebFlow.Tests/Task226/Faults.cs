using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using MahjongCodex.WebStream;
using Xunit;

namespace MahjongCodex.WebFlow.Tests.Task226;

public sealed partial class Replay
{
    private static string[] Rows(string format, int offset = 0, string name = "repeat") =>
        Read("TASK-222/streams.json").EnumerateArray().Single(c =>
            c.GetProperty("format").GetString() == format && c.GetProperty("name").GetString() == name)
        .GetProperty("rows").EnumerateArray().Select(row =>
        {
            var copy = JsonNode.Parse(row.GetRawText())!;
            copy["ts_ms"] = row.GetProperty("ts_ms").GetInt32() + offset;
            return Line(copy);
        }).ToArray();

    [Theory]
    [InlineData("east_only", 499)]
    [InlineData("east_only", 500)]
    [InlineData("hanchan", 499)]
    [InlineData("hanchan", 500)]
    public async Task EarlyAndRepeat(string format, int ms)
    {
        await using var log = new Log(format);
        var rows = Rows(format);
        foreach (var step in Read("TASK-226/steps.json").EnumerateArray())
        {
            if (step.TryGetProperty("delay", out _)) log.Now += TimeSpan.FromMilliseconds(ms);
            var source = step.TryGetProperty("stampOffset", out var delta) ? Rows(format, delta.GetInt32()) : rows;
            var chunk = string.Concat(step.GetProperty("rows").EnumerateArray().Select(i => source[i.GetInt32()]));
            var show = step.TryGetProperty(ms == 499 ? "inside" : "limit", out var key) ? key.GetString() : null;
            await log.Poll(chunk, show);
            if (step.TryGetProperty("active", out var active))
                Assert.Equal(active.GetString(), log.Flow.ActiveKey?.DecisionId);
        }
        Assert.Equal(new[] { "web-1/1/2", "web-1/1/10" }, log.Shown);
    }

    [Theory]
    [InlineData("east_only", 3500)]
    [InlineData("hanchan", 5000)]
    [InlineData("east_only", 5000)]
    [InlineData("hanchan", 3500)]
    public async Task LateAndDuplicate(string format, int ms)
    {
        await using var log = new Log(format);
        var r = Rows(format);
        await log.Poll(string.Concat(r[..3]));
        Assert.NotNull(log.Flow.ActiveKey);
        log.Now += TimeSpan.FromMilliseconds(ms);
        await log.Poll(r[3] + r[3]);
        await log.Poll(string.Concat(r[4..])); // unresolved previous draw blocks repeat
        Assert.Empty(log.Calls);
    }

    public static IEnumerable<object[]> Failures() =>
        from format in new[] { "east_only", "hanchan" }
        from fault in new[] { "missing", "replace", "rollback", "gap", "order", "broken" }
        select new object[] { format, fault };

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task CancelAndRecover(string format, string fault)
    {
        await using var log = new Log(format) { Hold = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        var r = Rows(format);
        var prefix = string.Concat(r[..4]);
        await log.Poll(prefix[..^12]);
        File.AppendAllText(log.FileName, prefix[^12..]);
        Assert.Null(await log.Flow.PollAsync());
        var late = await log.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(log.Flow.IsPending);
        Assert.Equal("web-1/1/2", Assert.Single(log.Calls));
        log.Cancelled = 1;
        File.AppendAllText(log.FileName, r[4][..12]);
        Assert.Null(await log.Flow.PollAsync());
        Assert.True(log.Flow.IsPending);
        switch (fault)
        {
            case "missing":
                File.Delete(log.FileName);
                Assert.Null(await log.Flow.PollAsync());
                Assert.Null(await log.Flow.PollAsync());
                File.WriteAllText(log.FileName, "");
                break;
            case "replace":
                File.WriteAllText(log.FileName + ".new", "");
                File.Move(log.FileName + ".new", log.FileName, true);
                break;
            case "rollback":
                log.Now -= TimeSpan.FromMilliseconds(1);
                Assert.Null(await log.Flow.PollAsync());
                log.Now += TimeSpan.FromMilliseconds(1);
                File.AppendAllText(log.FileName, r[4][12..]);
                break;
            case "gap": // skip the opponent draw
                File.AppendAllText(log.FileName, r[4][12..] + r[6]);
                break;
            case "order":
                File.AppendAllText(log.FileName, r[4][12..] + r[7] + r[5]);
                break;
            case "broken":
                File.AppendAllText(log.FileName, "!\n");
                break;
        }
        await log.Poll();
        Assert.Equal(SyncStatus.Desynchronized, log.Flow.Sync);
        Assert.Null(log.Flow.ActiveKey);
        Assert.Null(log.Flow.Snapshot);
        Assert.True(log.Token.IsCancellationRequested);
        var gate = log.Hold;
        log.Hold = null;
        await log.Poll(r[3] + r[4]);
        Assert.Null(log.Flow.Snapshot);
        if (fault is "replace" or "missing")
        {
            await log.Poll(prefix); // replayed evidence is never live
            Assert.Null(log.Flow.ActiveKey);
            await log.Poll("!\n");
        }
        var fresh = Rows(format, 1000, "pon_after_reach");
        await log.Poll(string.Concat(fresh[..^1]));
        var key = fault is "replace" or "missing" ? "web-3/1/6" : "web-2/1/6";
        Assert.Equal(key, log.Flow.ActiveKey?.DecisionId);
        gate.SetResult(late);
        await log.Poll();
        await log.Poll(fresh[^1], key);
        Assert.Equal(2, log.Calls.Count);
        Assert.Single(log.Shown);
    }

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public async Task SameBytesReplacementWhileHalfWritten(string format)
    {
        await using var log = new Log(format);
        var r = Rows(format);
        await log.Poll(string.Concat(r[..3]) + r[3][..12]);
        Assert.NotNull(log.Flow.ActiveKey);
        File.Copy(log.FileName, log.FileName + ".new");
        File.Move(log.FileName + ".new", log.FileName, true);
        await log.Poll();
        Assert.Null(log.Flow.ActiveKey);
        Assert.False(log.Flow.Snapshot!.Live);
        await log.Poll(r[3][12..]);
        Assert.Empty(log.Calls);
        await log.Poll("!\n");
        await log.Poll(string.Concat(Rows(format, 2000)[..4]), "web-3/1/2");
    }

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public async Task BurstDrainsBeforeDispatch(string format)
    {
        await using var log = new Log(format);
        var r = Rows(format);
        await log.Poll(string.Concat(r[..3]));
        var burst = string.Concat(Enumerable.Repeat(r[3], 512));
        Assert.True(burst.Length > 65536);
        for (int i = 0; i < 32; i++)
        {
            // Even a valid reference at the head is obsolete by the end of this poll.
            await log.Poll(burst + (i == 0 ? r[4] : ""));
            Assert.Null(log.Flow.ActiveKey);
        }
        Assert.Empty(log.Calls);
        await log.Poll(string.Concat(r[5..11]));
        Assert.Equal(32 * 512 + 10, log.Flow.Snapshot!.Sequence);
        await log.Poll("!\n");
        await log.Poll(string.Concat(Rows(format, 3000)[..4]), "web-2/1/2");
    }

    [Fact]
    public void GapAndBackfillAtGuardBoundary()
    {
        var guard = new Guard();
        var r = Rows("east_only");
        GuardResult Feed(int index, long seq, long epoch = 1) => guard.Feed(new(
            index == 3 ? RowKind.BotReaction : RowKind.MjaiEvent, epoch, seq, default, true,
            JsonElement.Parse(r[index])), default);
        Feed(0, 1);
        Feed(1, 2);
        Assert.True(Feed(2, 3).Allow);
        Assert.Equal("gap", Feed(3, 5).Reason);
        Assert.Equal("old_seq", Feed(3, 4).Reason);
        Assert.Equal("unsynced", Feed(2, 6).Reason);
        Assert.Equal("gap", Feed(3, 1, 2).Reason);
        Assert.Equal("old_epoch", Feed(3, 7).Reason);
        Assert.Equal("boundary", Feed(0, 2, 2).Reason);
    }
}
