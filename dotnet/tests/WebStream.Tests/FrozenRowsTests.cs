using System.Runtime.InteropServices;
using System.Text.Json;
using MahjongCodex.Domain;
using Xunit;

namespace MahjongCodex.WebStream.Tests;

public sealed class FrozenRowsTests
{
    private static readonly string Scratch = Path.GetFullPath("../../../../../../scratch", AppContext.BaseDirectory);
    private static string Demo => Environment.GetEnvironmentVariable("TASK600_DEMO") ?? Path.Combine(Scratch, "demo-v1");

    public sealed class DemoFactAttribute : FactAttribute
    {
        public DemoFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("TASK600_DEMO") is null && !Directory.Exists(Demo))
                Skip = "Supply frozen scratch/demo-v1 or set TASK600_DEMO per reports/TASK-600.";
        }
    }

    private sealed class Clock : IClock
    {
        public int Calls { get; private set; }
        public TimeSpan Now => TimeSpan.FromTicks(31 * ++Calls);
    }

    [DemoFact]
    public void AllTwentyMatchesMirrorReplayIndexEventByEvent()
    {
        int total = 0;
        for (int i = 1; i <= 20; i++)
        {
            string id = FormattableString.Invariant($"demo-{i:00}");
            using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Demo, id + ".json")));
            var clock = new Clock();
            using var rows = FrozenRows.Read(Demo, id, clock, default).GetEnumerator();
            Assert.Equal(0, clock.Calls);
            int seq = 0;
            foreach (var expected in doc.RootElement.GetProperty("events").EnumerateArray())
            {
                Assert.True(rows.MoveNext());
                var row = rows.Current;
                Assert.Equal(RowKind.MjaiEvent, row.Kind);
                Assert.Equal(1, row.Epoch);
                Assert.True(row.Live);
                Assert.Equal(++seq, row.Seq);
                Assert.Equal(seq, clock.Calls);
                Assert.Equal(TimeSpan.FromTicks(31 * seq), row.Seen);
                Assert.False(expected.TryGetProperty("annotations", out _));
                Assert.True(JsonElement.DeepEquals(JsonSerializer.SerializeToElement(
                    new { kind = "mjai_event", @event = expected }), row.Data));
            }
            Assert.False(rows.MoveNext());
            total += seq;
        }
        Assert.Equal(13826, total);
    }

    [DemoFact]
    public void CancellationBeforeOpenAndBetweenEvents()
    {
        using var source = new CancellationTokenSource();
        var clock = new Clock();
        using var rows = FrozenRows.Read(Demo, "demo-01", clock, source.Token).GetEnumerator();
        Assert.True(rows.MoveNext());
        source.Cancel();
        Assert.Throws<OperationCanceledException>(() => rows.MoveNext());
        Assert.Throws<OperationCanceledException>(() =>
            FrozenRows.Read("", "demo-01", clock, source.Token).First());
        Assert.Equal(1, clock.Calls);
    }

    [Theory]
    [InlineData("demo-00")]
    [InlineData("demo-21")]
    [InlineData("demo-1")]
    [InlineData("demo-０１")]
    [InlineData("DEMO-01")]
    [InlineData("../demo-01")]
    [InlineData("demo-01.json")]
    [InlineData("inspector")]
    public void OnlyExactIds(string id) =>
        Assert.Throws<ArgumentException>(() => FrozenRows.Read(Demo, id, new Clock(), default).First());

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool CreateHardLinkW(string name, string target, IntPtr security);

    [DemoFact]
    public void OneFileOnlyAndNeverEmitUnverifiedBytes()
    {
        var root = Directory.CreateDirectory(Path.Combine(Scratch, Guid.NewGuid().ToString("N"), "demo-v1"));
        string file = Path.Combine(root.FullName, "demo-01.json");
        string link = Path.Combine(root.FullName, "other");
        var clock = new Clock();
        try
        {
            File.Copy(Path.Combine(Demo, "demo-01.json"), file);
            var rows = FrozenRows.Read(root.FullName, "demo-01", clock, default);
            Assert.Equal("start_game", rows.First().Data.GetProperty("event").GetProperty("type").GetString());
            Assert.True(CreateHardLinkW(link, file, IntPtr.Zero));
            Assert.Throws<IOException>(() => rows.First());
            File.Delete(link);
            File.AppendAllText(file, " ");
            Assert.Throws<InvalidDataException>(() => rows.First());
            File.Copy(Path.Combine(Demo, "demo-02.json"), file, true);
            Assert.Throws<InvalidDataException>(() => rows.First());
            File.WriteAllBytes(file, new byte[100001]);
            Assert.Throws<InvalidDataException>(() => rows.First());
            File.Delete(file);
            Assert.Throws<IOException>(() => rows.First());
            Assert.Equal(1, clock.Calls);
        }
        finally
        {
            File.Delete(link);
            File.Delete(file);
            root.Delete();
            root.Parent!.Delete();
        }
    }

    [Fact]
    public void RejectTraversalAndWrongRoot()
    {
        foreach (string path in new[] { Demo + "/../demo-v1", Demo + "/logs", @"\\host\share\demo-v1" })
            Assert.Throws<ArgumentException>(() => FrozenRows.Read(path, "demo-01", new Clock(), default).First());
    }

    public sealed class JunctionFactAttribute : FactAttribute
    {
        public JunctionFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("TASK600_LINK") is null)
                Skip = "Prepare the local junction per reports/TASK-600 and set TASK600_LINK.";
        }
    }

    [JunctionFact]
    public void RejectParentJunction()
    {
        string path = Environment.GetEnvironmentVariable("TASK600_LINK")!;
        Assert.True(Directory.GetParent(path)!.Attributes.HasFlag(FileAttributes.ReparsePoint));
        Assert.True(File.Exists(Path.Combine(path, "demo-01.json")));
        Assert.Throws<IOException>(() => FrozenRows.Read(path, "demo-01", new Clock(), default).First());
    }
}
