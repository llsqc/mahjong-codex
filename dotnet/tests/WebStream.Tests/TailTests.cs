using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.WebStream.Tests;

public sealed class TailTests : IDisposable
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool CreateHardLink(string name, string existing, IntPtr security);

    private readonly string root;
    private readonly string path;
    private static readonly TimeSpan Now = TimeSpan.FromSeconds(10);
    private static string Line(object data) => JsonSerializer.Serialize(data) + "\n";
    private static string Event(object evt, long stamp = 1) =>
        Line(new { kind = "mjai_event", ts_ms = stamp, @event = evt, meta = "private" });
    private static readonly string Game = Event(new { type = "start_game", id = 2,
        names = new[] { "private", "b", "c", "d" }, uuid = "private" });
    private static readonly string Hand = Event(new { type = "start_kyoku", bakaze = "E", kyoku = 1,
        oya = 0, honba = 0, kyotaku = 0, dora_marker = "C", scores = Enumerable.Repeat(25000, 4),
        tehais = Enumerable.Range(0, 4).Select(i => Enumerable.Repeat(i == 2 ? "3s" : "9p", 13)) });
    private static readonly string Draw = Event(new { type = "tsumo", actor = 2, pai = "5mr" });
    private static string Bot(int actor = 2, int who = 2) => Line(new { kind = "bot_reaction", ts_ms = 3,
        actor_id = actor, reaction_ms = 2.5, token = "private",
        trigger = new { type = "tsumo", actor = 1, pai = "9p", meta = "private" },
        action = new { type = "dahai", actor = who, pai = "5mr", tsumogiri = true, account = "private" } });

    public TailTests()
    {
        var repo = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(repo.FullName, "migration", "fixtures")))
            repo = repo.Parent ?? throw new DirectoryNotFoundException();
        root = Path.Combine(repo.FullName, "scratch", "stream-" + Guid.NewGuid().ToString("N"));
        path = Path.Combine(root, "logs", "session", "inspector.jsonl");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, []);
    }

    public void Dispose() => Directory.Delete(root, true);
    private void Append(string data) => File.AppendAllText(path, data);
    private static void IsReset(WebRow row, long epoch, string reason)
    {
        Assert.Equal((RowKind.Reset, epoch, 1L, Now, false), (row.Kind, row.Epoch, row.Seq, row.Seen, row.Live));
        Assert.Equal(JsonSerializer.Serialize(new { reason }), row.Data.GetRawText());
    }

    [Fact]
    public async Task FrozenExpiredCaseThroughBothPorts()
    {
        var sample = Fixtures.Load()["guard.expired"];
        var input = sample.Input.GetProperty("rows");
        await using IWebTail tail = new Tail(path);
        foreach (var row in input.EnumerateArray()) Append(Line(row.GetProperty("data")));
        var clock = new ManualClock(Now);
        var rows = await tail.PollAsync(clock.Now, default);
        ISyncGuard guard = new Guard();
        var output = new List<object>();
        for (int i = 0; i < rows.Length; ++i)
        {
            ParityAssert.Equal(sample.Id, input[i].GetProperty("data"), rows[i].Data);
            clock.AdvanceTo(TimeSpan.FromSeconds(sample.Input.GetProperty("now")[i].GetDouble()));
            var result = guard.Feed(rows[i], clock.Now);
            output.Add(new { op = result.Operation.ToString().ToLowerInvariant(), allow = result.Allow, reason = result.Reason });
        }
        sample.AssertExpected(JsonSerializer.SerializeToElement(output));
    }

    [Fact]
    public async Task OldHalfLineAndIgnoredKinds()
    {
        Append(Game + Bot()[..^2]);
        await using IWebTail tail = new Tail(path);
        Append(Bot()[^2..] + Line(new { kind = "other" }) + Bot());
        var rows = await tail.PollAsync(Now, default);
        Assert.Equal(new[] { false, false, true }, rows.Select(r => r.Live));
        Assert.Equal(new long[] { 1, 2, 3 }, rows.Select(r => r.Seq));
        Assert.All(rows, r => Assert.Equal((1L, Now), (r.Epoch, r.Seen)));
        ParityAssert.Equal("tail.game", JsonSerializer.SerializeToElement(new { kind = "mjai_event", ts_ms = 1,
            @event = new { type = "start_game", id = 2 } }), rows[0].Data);
        Assert.Empty(await tail.PollAsync(Now, default));
    }

    [Fact]
    public async Task SplitUtf8AndCrLf()
    {
        await using var tail = new Tail(path);
        foreach (byte b in Encoding.UTF8.GetBytes(Game.Replace("private", "甲")[..^1] + "\r"))
        {
            using (var writer = File.Open(path, FileMode.Append)) writer.WriteByte(b);
            Assert.Empty(await tail.PollAsync(Now, default));
        }
        Append("\n");
        Assert.True(Assert.Single(await tail.PollAsync(Now, default)).Live);
    }

    [Fact]
    public async Task OnlySelectedSeatCanExposeHandOrProposedAction()
    {
        await using var tail = new Tail(path);
        Append(Hand + Bot() + Game + Hand + Bot(1, 1) + Bot(2, 1) + Bot() + Event(new { type = "end_game" }) + Hand);
        var rows = await tail.PollAsync(Now, default);
        Assert.Equal(6, rows.Length);
        var output = JsonSerializer.Serialize(rows);
        Assert.DoesNotContain("private", output);
        Assert.DoesNotContain("9p", output);
        Assert.DoesNotContain("inspector", output);
        foreach (int i in new[] { 0, 2, 5 })
        {
            var hands = rows[i].Data.GetProperty("event").GetProperty("tehais");
            for (int s = 0; s < 4; ++s)
                Assert.Equal(Enumerable.Repeat(i == 2 && s == 2 ? "3s" : "?", 13),
                    hands[s].EnumerateArray().Select(t => t.GetString()));
        }
        ParityAssert.Equal("tail.bot", JsonSerializer.SerializeToElement(new { kind = "bot_reaction", actor_id = 2,
            ts_ms = 3, trigger = new { type = "tsumo", actor = 1, pai = "?" }, reaction_ms = 2.5,
            action = new { type = "dahai", actor = 2, pai = "5mr", tsumogiri = true } }), rows[3].Data);
    }

    [Fact]
    public async Task CorruptionClearsSeatAndRequiresFullPrefixWithoutReissuing()
    {
        await using var tail = new Tail(path);
        var guard = new Guard();
        Append(Game + Hand + Bot() + Draw + "bad\n" + Bot() + Draw + Game + Hand + Bot() + Draw +
            Event(new { type = "tsumo", actor = 2, pai = "5mr" }, 4));
        var rows = await tail.PollAsync(Now, default);
        IsReset(rows[4], 2, "invalid");
        Assert.Equal("?", rows[5].Data.GetProperty("event").GetProperty("pai").GetString());
        Assert.Equal(new[] { "boundary", "boundary", "live", "live", "source_reset", "unsynced",
            "boundary", "boundary", "replay", "replay", "live" }, rows.Select(r => guard.Feed(r, Now).Reason));
    }

    [Fact]
    public async Task InvalidDataProducesOnlyShortCodes()
    {
        await using var tail = new Tail(path);
        using (var file = File.Open(path, FileMode.Append)) file.Write([255, 10]);
        Append("{\"kind\":\"other\",\"x\":{\"a\":1,\"\\u0061\":2}}\nnull\n\n" +
            Event(new { type = "unknown" }) + Event(new { type = "start_game", id = true }) +
            Event(new { type = "start_game", id = 0, names = new[] { "private" } }) +
            Event(new { type = "dahai", actor = 1, pai = "private", tsumogiri = true }) + Game);
        var rows = await tail.PollAsync(Now, default);
        Assert.Equal(9, rows.Length);
        for (int i = 0; i < 8; i++) IsReset(rows[i], 2 + i, "invalid");
        Assert.Equal((9L, 2L), (rows[^1].Epoch, rows[^1].Seq));
    }

    [Fact]
    public async Task OversizeSkipsExactlyOneLineAndResumesAcrossBlocks()
    {
        await using var tail = new Tail(path);
        Append(new string('x', 65536));
        Assert.Empty(await tail.PollAsync(Now, default));
        Append(new string('x', 200000));
        IsReset(Assert.Single(await tail.PollAsync(Now, default)), 2, "oversize");
        Append(Game + Game + string.Concat(Enumerable.Repeat(Bot(), 1000)));
        var rows = await tail.PollAsync(Now, default);
        Assert.Equal(Enumerable.Range(2, 1001).Select(n => (long)n), rows.Select(r => r.Seq));
        Assert.All(rows, row => Assert.True(row.Live));
    }

    [Fact]
    public async Task ReplacementAndRegrowthDoNotJoinPartialRecords()
    {
        Append(Game + Bot()[..^1]);
        await using var tail = new Tail(path);
        Assert.Single(await tail.PollAsync(Now, default));
        var temp = Path.Combine(root, "replacement");
        File.WriteAllText(temp, Game + Bot());
        File.Move(temp, path, true);
        var rows = await tail.PollAsync(Now, default);
        IsReset(rows[0], 2, "replaced");
        Assert.Equal(3, rows.Length);
        Assert.All(rows, r => Assert.False(r.Live));
        File.WriteAllText(path, Bot() + Game + Bot());
        rows = await tail.PollAsync(Now, default);
        IsReset(rows[0], 3, "truncated");
        Assert.Equal(3, rows.Length);
        Assert.All(rows, r => Assert.False(r.Live));
        File.WriteAllBytes(path, []);
        IsReset(Assert.Single(await tail.PollAsync(Now, default)), 4, "truncated");
        Append(Game);
        Assert.True(Assert.Single(await tail.PollAsync(Now, default)).Live);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MissingFileResetOnceAndRecoverAsHistory(bool recoverImmediately)
    {
        File.Delete(path);
        await using var tail = new Tail(path);
        if (!recoverImmediately)
        {
            IsReset(Assert.Single(await tail.PollAsync(Now, default)), 2, "unreadable");
            Assert.Empty(await tail.PollAsync(Now, default));
        }
        Append(Game);
        var rows = await tail.PollAsync(Now, default);
        if (recoverImmediately) IsReset(rows[0], 2, "unreadable");
        Assert.Equal((2L, 2L, false), (rows[^1].Epoch, rows[^1].Seq, rows[^1].Live));
        await tail.DisposeAsync();
        Append(Game);
        Assert.Empty(await tail.PollAsync(Now, default));
    }

    [Fact]
    public async Task LostFileDiscardsPendingAndRestoresHistory()
    {
        await using var tail = new Tail(path);
        Append(Game + Bot()[..^1]);
        Assert.Single(await tail.PollAsync(Now, default));
        using (File.Open(path, FileMode.Open, FileAccess.Write, FileShare.None))
        {
            IsReset(Assert.Single(await tail.PollAsync(Now, default)), 2, "unreadable");
            Assert.Empty(await tail.PollAsync(Now, default));
        }
        Append("\n" + Game);
        var rows = await tail.PollAsync(Now, default);
        Assert.Equal(new long[] { 2, 3, 4 }, rows.Select(r => r.Seq));
        Assert.All(rows, row => Assert.False(row.Live));
    }

    [Fact]
    public async Task OverflowingFloatResetsEvenOnUnrelatedLine()
    {
        await using var tail = new Tail(path);
        Append("{\"kind\":\"other\",\"meta\":1e999}\n");
        IsReset(Assert.Single(await tail.PollAsync(Now, default)), 2, "invalid");
    }

    [Fact]
    public async Task CancelBeforePollDoesNotAdvance()
    {
        await using var tail = new Tail(path);
        Append(Game);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tail.PollAsync(Now, new(true)).AsTask());
        Assert.True(Assert.Single(await tail.PollAsync(Now, default)).Live);
    }

    [Fact]
    public async Task UnsafePathsAndHardLinks()
    {
        foreach (string bad in new[] { "other.jsonl", "inspector.jsonl", "logs/a/b/inspector.jsonl",
            "SeNsItIvE/logs/a/inspector.jsonl", "User Data/logs/a/inspector.jsonl", "../logs/a/inspector.jsonl" })
            Assert.Equal("path", Assert.Throws<ArgumentException>(() => new Tail(Path.Combine(root, bad))).Message);
        await using var tail = new Tail(path);
        Assert.True(CreateHardLink(Path.Combine(root, "link"), path, IntPtr.Zero));
        Assert.Throws<ArgumentException>(() => new Tail(path));
        IsReset(Assert.Single(await tail.PollAsync(Now, default)), 2, "unreadable");
    }

    [Fact]
    public async Task PublicEventsPreserveRedTilesAndScores()
    {
        object[] events = [
            new { type = "chi", actor = 1, target = 0, pai = "3m", consumed = new[] { "4m", "5mr" } },
            new { type = "pon", actor = 1, target = 0, pai = "C", consumed = new[] { "C", "C" } },
            new { type = "ankan", actor = 1, consumed = Enumerable.Repeat("C", 4) },
            new { type = "kakan", actor = 1, pai = "C", consumed = Enumerable.Repeat("C", 3) },
            new { type = "daiminkan", actor = 1, target = 0, pai = "C", consumed = Enumerable.Repeat("C", 3) },
            new { type = "dora", dora_marker = "F" }, new { type = "reach", actor = 1 },
            new { type = "reach_accepted", actor = 1 }, new { type = "hora", actor = 1, target = 2 },
            new { type = "end_kyoku" }, new { type = "ryukyoku", deltas = new int[4] }
        ];
        await using var tail = new Tail(path);
        Append(string.Concat(events.Select(evt => Event(evt))));
        var rows = await tail.PollAsync(Now, default);
        ParityAssert.Equal("tail.public", JsonSerializer.SerializeToElement(events),
            JsonSerializer.SerializeToElement(rows.Select(r => r.Data.GetProperty("event"))));
    }
}
