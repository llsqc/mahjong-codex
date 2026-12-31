using MahjongCodex.Domain.Validation;
using Xunit;

namespace MahjongCodex.Vision.Tests.Validation;

public sealed class TableAnalyserTests
{
    private readonly IAnalyser analyser = new TableAnalyser();
    private Observation Read(Pixels p) => analyser.Inspect(p, default);
    private static Reading Find(Observation observation, string name) =>
        Assert.Single(observation.Readings, r => r.Region == name);

    [Fact]
    public void SequenceIsVisibleAndBounded()
    {
        var waiting = Read(TableAnalyser.Fixture(0));
        Assert.False(waiting.Table || waiting.End);
        Assert.Empty(waiting.Readings);
        for (int step = 1; step <= 60; ++step)
        {
            var p = TableAnalyser.Fixture(step);
            var obs = Read(p with { Bgr = (byte[])p.Bgr.Clone() });
            Assert.Equal(step < 60, obs.Table);
            Assert.Equal(step == 60, obs.End);
            Assert.Empty(obs.Issues);
            Assert.Equal(obs.Readings.Length, obs.Readings.Select(r => r.Region).Distinct().Count());
            foreach (var r in obs.Readings)
            {
                Assert.InRange(r.Confidence, .01, 1);
                Assert.InRange(r.Bounds.X, 0, p.Width - 1);
                Assert.InRange(r.Bounds.Y, 0, p.Height - 1);
                Assert.InRange(r.Bounds.Width, 1, p.Width - r.Bounds.X);
                Assert.InRange(r.Bounds.Height, 1, p.Height - r.Bounds.Y);
                Assert.NotEmpty(r.Values);
                foreach (var v in r.Values)
                    if (r.Region.StartsWith("score_") || r.Region == "center")
                    {
                        Assert.Matches("^(0|[1-9][0-9]{0,5})$", v);
                        Assert.InRange(int.Parse(v), 0, 100000);
                    }
                    else Assert.Matches("^([mps][0-9]|z[1-7])$", v);
            }
            Assert.Equal(100000, obs.Readings.Where(r => r.Region.StartsWith("score_"))
                .Sum(r => int.Parse(Assert.Single(r.Values))));
            if (step == 60) break;
            Assert.Equal(step < 40 ? 13 : 10, Find(obs, "hand").Values.Length);
            Assert.Equal(step % 8 == 1, obs.Readings.Any(r => r.Region == "draw"));
            Assert.Equal(step / 2, obs.Readings.Where(r => r.Region.StartsWith("river_"))
                .Sum(r => r.Values.Length));
            Assert.Equal("p4", Assert.Single(Find(obs, "dora").Values));
            Assert.Equal(70 - (step + 1) / 2, int.Parse(Assert.Single(Find(obs, "center").Values)));
            Assert.Equal(new[] { 12, 24, 40, 48 }.Count(t => step >= t),
                obs.Readings.Count(r => r.Region.StartsWith("meld_")));
        }
    }

    [Fact]
    public void ExchangingVisibleTilesChangesRecognition()
    {
        var p = TableAnalyser.Fixture(1);
        var first = Read(p);
        var hand = Find(first, "hand");
        var draw = Find(first, "draw");
        Assert.Equal("m1", hand.Values[0]);
        Assert.Contains("m0", hand.Values);
        Assert.Contains("s0", hand.Values);
        Assert.Equal("p0", Assert.Single(draw.Values));
        for (int y = 0; y < draw.Bounds.Height; ++y)
            for (int i = 0; i < draw.Bounds.Width * 3; ++i)
            {
                int a = ((hand.Bounds.Y + y) * p.Width + hand.Bounds.X) * 3 + i;
                int b = ((draw.Bounds.Y + y) * p.Width + draw.Bounds.X) * 3 + i;
                (p.Bgr[a], p.Bgr[b]) = (p.Bgr[b], p.Bgr[a]);
            }
        var changed = Read(p);
        Assert.Equal("m1", Assert.Single(Find(changed, "draw").Values));
        Assert.Equal("p0", Find(changed, "hand").Values[0]);
        var next = Read(TableAnalyser.Fixture(2));
        Assert.Equal("m1", Assert.Single(Find(next, "river_0").Values));
        Assert.Equal("p0", Find(next, "hand").Values[0]);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 4)]
    public void Reframe(int numerator, int denominator)
    {
        var p = TableAnalyser.Fixture(53);
        int Scale(int n) => n * numerator / denominator;
        int w = Scale(p.Width), h = Scale(p.Height);
        var border = new Pixels(w + 77, h + 45, new byte[(w + 77) * (h + 45) * 3]);
        for (int y = 0; y < h; ++y)
            for (int x = 0; x < w; ++x)
                Array.Copy(p.Bgr, (y * denominator / numerator * p.Width + x * denominator / numerator) * 3,
                    border.Bgr, ((y + 14) * border.Width + x + 23) * 3, 3);
        var shifted = Read(border);
        Assert.True(shifted.Table);
        Assert.Empty(shifted.Issues);
        foreach (var r in Read(p).Readings)
        {
            var found = Find(shifted, r.Region);
            Assert.Equal(r.Values, found.Values);
            Assert.InRange(found.Bounds.X - Scale(r.Bounds.X), 23, 24);
            Assert.InRange(found.Bounds.Y - Scale(r.Bounds.Y), 14, 15);
        }
    }

    [Theory]
    [InlineData("river_2", "unknown_tile")]
    [InlineData("hand", "unknown_tile")]
    [InlineData("score_1", "unreadable")]
    [InlineData("center", "unreadable")]
    [InlineData("meld_3", "unknown_tile")]
    [InlineData("dora", "unknown_tile")]
    public void ErasedRegionsDoNotReusePreviousResults(string name, string issue)
    {
        var p = TableAnalyser.Fixture(59);
        var box = Find(Read(p), name).Bounds;
        for (int y = box.Y; y < box.Y + box.Height; ++y)
            Array.Clear(p.Bgr, (y * p.Width + box.X) * 3, box.Width * 3);
        var obs = Read(p);
        Assert.Contains(issue, obs.Issues);
        Assert.Empty(Find(obs, name).Values);
        Assert.Equal(0, Find(obs, name).Confidence);
    }

    [Fact]
    public void IncompleteStandingsAreNotTerminal()
    {
        var p = TableAnalyser.Fixture(60);
        var box = Find(Read(p), "score_2").Bounds;
        for (int y = box.Y; y < box.Y + box.Height; ++y)
            Array.Clear(p.Bgr, (y * p.Width + box.X) * 3, box.Width * 3);
        var obs = Read(p);
        Assert.False(obs.Table || obs.End);
        Assert.Empty(obs.Readings);
    }

    [Fact]
    public void RejectMalformedNoiseAndSolidColor()
    {
        foreach (var p in new Pixels[] { null!, new(0, 2, []), new(1, 1, null!), new(960, 540, [1]),
                     new(int.MaxValue, int.MaxValue, []) })
            Assert.Equal("invalid_frame", Assert.Single(Read(p).Issues));
        var frame = TableAnalyser.Fixture(0);
        new Random(601).NextBytes(frame.Bgr);
        Assert.Empty(Read(frame).Readings);
        for (int i = 0; i < frame.Bgr.Length; i += 3)
        {
            frame.Bgr[i] = 98;
            frame.Bgr[i + 1] = 108;
            frame.Bgr[i + 2] = 23;
        }
        Assert.False(Read(frame).Table);
        Assert.Throws<ArgumentOutOfRangeException>(() => TableAnalyser.Fixture(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TableAnalyser.Fixture(61));
    }

    [Fact]
    public void MildBrightnessShiftKeepsVisibleFacesButRedZeroRequiresRedInk()
    {
        var frame = TableAnalyser.Fixture(1);
        for (int i = 0; i < frame.Bgr.Length; ++i) frame.Bgr[i] = (byte)(frame.Bgr[i] * .92);
        var before = Read(frame);
        Assert.Empty(before.Issues);
        var box = Find(before, "draw").Bounds;
        for (int y = box.Y; y < box.Y + box.Height; ++y)
            for (int x = box.X; x < box.X + box.Width; ++x)
            {
                int i = (y * frame.Width + x) * 3;
                if (frame.Bgr[i + 1] > 100) continue;
                frame.Bgr[i] = 55;
                frame.Bgr[i + 1] = 38;
                frame.Bgr[i + 2] = 24;
            }
        var after = Read(frame);
        Assert.Contains("unknown_tile", after.Issues);
        Assert.Empty(Find(after, "draw").Values);
    }

    [Fact]
    public void CroppedTableIsNotCalibrated()
    {
        var p = TableAnalyser.Fixture(24);
        var cropped = new Pixels(p.Width, 320, p.Bgr[..(320 * p.Width * 3)]);
        var obs = Read(cropped);
        Assert.Equal("geometry", Assert.Single(obs.Issues));
        Assert.False(obs.Table || obs.End);
        Assert.Empty(obs.Readings);
    }

    [Fact]
    public void CancelBeforeInspect() => Assert.Throws<OperationCanceledException>(() =>
        analyser.Inspect(TableAnalyser.Fixture(1), new CancellationToken(true)));
}
