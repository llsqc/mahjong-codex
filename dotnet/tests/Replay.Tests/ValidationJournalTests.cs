using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using MahjongCodex.Domain.Validation;
using Xunit;

namespace MahjongCodex.Replay.Tests;

public sealed class ValidationJournalTests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateDirectory(
        Path.Combine(AppContext.BaseDirectory, "../../../../../../scratch", $"task401-{Guid.NewGuid():N}"));
    public void Dispose() => root.Delete(recursive: true);
    private ValidationJournal Start() => new(root.FullName);
    private static byte[] Png => Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGNgYGAAAAAEAAH2FzhVAAAAAElFTkSuQmCC");
    private static Sample Frame(long seq, bool fault = false, bool table = true, bool end = false) =>
        new(seq, seq * 1000, 640, 360, 96, (int)seq,
            new(table, end, table ? [new("hand", new(0, 0, 50, 10), ["m0", "z7"], .94)] : [],
                fault ? ["uncertain"] : []));
    private static string Log(ValidationJournal j) => Path.Combine(j.SessionDirectory, "recognition.jsonl");
    private static string[] Files(ValidationJournal j, string folder) =>
        Directory.GetFiles(Path.Combine(j.SessionDirectory, folder)).Select(p => Path.GetFileName(p)).Order().ToArray();

    [Fact]
    public void SessionsRestoreStateAndPerformance()
    {
        using var a = Start();
        using var b = Start();
        Assert.NotEqual(a.SessionDirectory, b.SessionDirectory);
        Sample[] samples = [Frame(0, table: false), Frame(1), Frame(2), Frame(3, true), Frame(4, end: true)];
        var changes = samples.Select(s => a.Append(s, Png)).ToArray();
        Assert.Contains("等待牌桌", changes[0]);
        Assert.Contains("进入牌桌", changes[1]);
        Assert.Empty(changes[2]);
        Assert.Contains("识别异常", changes[3]);
        Assert.Contains("识别恢复", changes[4]);
        Assert.Contains("对局结束", changes[4]);
        a.Finish();
        a.Finish();
        Assert.Throws<ObjectDisposedException>(() => a.Append(Frame(5), null));
        Assert.Equal(3, a.Keys);
        Assert.Equal(1, a.Faults);
        var replay = ValidationJournal.Replay(a.SessionDirectory).ToArray();
        Assert.Equal(JsonSerializer.Serialize(samples), JsonSerializer.Serialize(replay));
        for (int i = 0; i < samples.Length; i++) Assert.Equal(changes[i], b.Append(replay[i], null));
        b.Finish();
        Assert.Empty(Files(b, "keyframes"));
        Assert.Empty(Files(b, "clips"));
        Assert.Equal(File.ReadAllText(Path.Combine(a.SessionDirectory, "events.jsonl")),
            File.ReadAllText(Path.Combine(b.SessionDirectory, "events.jsonl")));
        var perf = File.ReadAllLines(Path.Combine(a.SessionDirectory, "performance.jsonl"));
        Assert.Equal(5, perf.Length);
        Assert.Equal("{\"Seq\":4,\"Millis\":4000,\"LatencyMs\":4}", perf[4]);
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(a.SessionDirectory, "summary.json")));
        var summary = doc.RootElement;
        Assert.Equal(5, summary.GetProperty("Frames").GetInt32());
        Assert.Equal(3, summary.GetProperty("Keys").GetInt32());
        Assert.Equal(1, summary.GetProperty("Faults").GetInt32());
        Assert.Equal(4000, summary.GetProperty("DurationMs").GetInt64());
        Assert.Equal(2, summary.GetProperty("AverageLatencyMs").GetDouble());
        Assert.Equal(4, summary.GetProperty("MaxLatencyMs").GetInt32());
    }

    [Fact]
    public void OverlappingClipsRespectTimeAndCopyCallerBuffers()
    {
        using var j = Start();
        for (int i = 0; i <= 9; i++)
        {
            var png = Png;
            var s = Frame(i, i is 3 or 5, i != 2);
            j.Append(s, i == 6 ? null : png);
            Array.Clear(png);
            if (s.Observation.Table) s.Observation.Readings[0].Values[0] = "untrusted";
        }
        j.Finish();
        Assert.Equal(2, j.Faults);
        Assert.Equal(new[] { 1, 3, 4, 5, 7 }.Select(i => $"{i:D12}.png"), Files(j, "clips"));
        foreach (var file in Directory.GetFiles(Path.Combine(j.SessionDirectory, "clips")))
            Assert.Equal(Png, File.ReadAllBytes(file));
        Assert.DoesNotContain("untrusted", File.ReadAllText(Log(j)));
    }

    [Fact]
    public void BufferIsBoundedEvenAtSameMillis()
    {
        using var j = Start();
        for (int i = 0; i < 150; i++) j.Append(Frame(i) with { Millis = 0 }, Png);
        j.Append(Frame(150, true) with { Millis = 0 }, null);
        Assert.Equal(128, Files(j, "clips").Length);
        Assert.Equal("000000000022.png", Files(j, "clips")[0]);
        Assert.Equal(1, j.Keys);
    }

    [Fact]
    public void RejectUnsafeReadingsAndOrderBeforeWriting()
    {
        using var j = Start();
        var first = Frame(1);
        var s = Frame(2);
        var r = s.Observation.Readings[0];
        j.Append(first, null);
        void Reject(Sample bad) => Assert.Throws<InvalidDataException>(() => j.Append(bad, Png));
        Reject(first);
        Reject(s with { Millis = 999 });
        Reject(s with { Dpi = 0 });
        Reject(s with { LatencyMs = -1 });
        Reject(s with { Observation = s.Observation with { Issues = ["private_text"] } });
        foreach (var bad in new Reading[] { r with { Confidence = double.NaN }, r with { Confidence = 1.1 },
            r with { Region = "nickname" }, r with { Values = ["z0"] }, r with { Values = ["m10"] },
            r with { Bounds = new(int.MaxValue, 0, 1, 1) }, r with { Region = "buttons", Values = ["pon"] },
            r with { Region = "center", Values = ["01"] }, r with { Region = "timer", Values = ["-1"] },
            r with { Region = "score_0", Values = ["100001"] }, r with { Values = [null!] } })
            Reject(s with { Observation = s.Observation with { Readings = [bad] } });

        Assert.Empty(Files(j, "keyframes"));
        j.Append(s with { Observation = s.Observation with
        {
            Readings = [r with { Region = "center", Values = ["0", "100000"] }, r with { Region = "draw", Values = [] }]
        } }, null);
        j.Finish();
        Assert.Equal(2, File.ReadAllLines(Log(j)).Length);
    }

    [Fact]
    public void OnlyConfirmedTableCanStoreCleanPng()
    {
        using var j = Start();
        j.Append(Frame(0, true, false), Png);
        Assert.Empty(Files(j, "clips"));
        Assert.Empty(Files(j, "keyframes"));
        var png = Png;
        byte[] text = Convert.FromBase64String("AAAAA3RFWHR4AHlF2/Mo");
        foreach (var bytes in new byte[][] { [], [1, 2, 3], png[..^1], [.. png, 0],
            [.. png[..33], .. text, .. png[33..]], new byte[4194305] })
            Assert.Throws<InvalidDataException>(() => j.Append(Frame(1), bytes));
        png[20] ^= 1;
        Assert.Throws<InvalidDataException>(() => j.Append(Frame(1), png));
        Assert.Equal(0, j.Keys);
        j.Finish();
        Assert.Single(File.ReadAllLines(Log(j)));

    }

    [Fact]
    public void InvalidReplayIsRejectedAndHandlesReleased()
    {
        using var j = Start();
        j.Append(Frame(1), null);
        j.Dispose();
        string row = File.ReadAllText(Log(j));
        foreach (var bad in new[] { row + row, row[..^1], "null\n", "{\n", row.Replace("hand", "secret"),
            row.Replace("\"Seq\":1", "\"Seq\":1,\"Seq\":1"), row.Replace("\"Seq\":1", "\"Seq\":1,\"Other\":1"),
            new string(' ', 65537) + "\n" })
        {
            File.WriteAllText(Log(j), bad);
            Assert.Throws<InvalidDataException>(() => ValidationJournal.Replay(j.SessionDirectory).ToArray());
        }
        File.WriteAllText(Log(j), row);
        File.Delete(Path.Combine(j.SessionDirectory, "summary.json"));
        Assert.Single(ValidationJournal.Replay(j.SessionDirectory));
    }

    [Fact]
    public void RejectTraversalJunctionAndHardLink()
    {
        using var j = Start();
        j.Append(Frame(1), null);
        j.Finish();
        string outside = Path.Combine(root.FullName, "junction");
        Assert.Throws<InvalidDataException>(() => new ValidationJournal(Path.Combine(root.FullName, "dir", "..")));
        Assert.Throws<InvalidDataException>(() => ValidationJournal.Replay(Path.Combine(j.SessionDirectory, "..")).ToArray());
        using var proc = Process.Start(new ProcessStartInfo("cmd.exe",
            $"/d /c mklink /J \"{outside}\" \"{j.SessionDirectory}\"") { CreateNoWindow = true })!;
        proc.WaitForExit();
        Assert.Equal(0, proc.ExitCode);
        try
        {
            Assert.Throws<InvalidDataException>(() => new ValidationJournal(outside));
            Assert.Throws<InvalidDataException>(() => ValidationJournal.Replay(outside).ToArray());
        }
        finally { Directory.Delete(outside); }
        Assert.True(CreateHardLinkW(Path.Combine(root.FullName, "alias"), Log(j), IntPtr.Zero));
        Assert.Throws<InvalidDataException>(() => ValidationJournal.Replay(j.SessionDirectory).ToArray());
    }

    [Fact]
    public void FailedImageWriteDoesNotOverwriteOrCommitAnotherSample()
    {
        using var j = Start();
        j.Append(Frame(1), null);
        var obstacle = Path.Combine(j.SessionDirectory, "keyframes", "000000000002.png");
        File.WriteAllText(obstacle, "sentinel");
        Assert.Throws<IOException>(() => j.Append(Frame(2), Png));
        Assert.Throws<ObjectDisposedException>(() => j.Append(Frame(3), null));
        j.Dispose();
        Assert.Equal("sentinel", File.ReadAllText(obstacle));
        Assert.False(File.Exists(Path.Combine(j.SessionDirectory, "summary.json")));
        Assert.Equal(1, Assert.Single(ValidationJournal.Replay(j.SessionDirectory)).Seq);
    }

    [Fact]
    public void EmptySessionAndDisposeAreSafe()
    {
        using var j = Start();
        j.Dispose();
        j.Dispose();
        Assert.Empty(ValidationJournal.Replay(j.SessionDirectory));
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(j.SessionDirectory, "summary.json")));
        Assert.All(doc.RootElement.EnumerateObject(), item => Assert.Equal(0, item.Value.GetDouble()));
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool CreateHardLinkW(string path, string existing, IntPtr security);
}
