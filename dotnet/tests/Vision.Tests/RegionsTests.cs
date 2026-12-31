using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.Vision.Tests;

public class RegionsTests
{
    private readonly SteamRegions tracker = new(new(10, 10), new Dictionary<string, PixelRect>
    {
        ["hand"] = new(1, 2, 6, 3), ["clock"] = new(8, 0, 2, 1)
    }, fullInterval: 3);
    private static readonly PixelRect FrameRect = new(-800, 30, 200, 150);
    private static readonly Anchor Table = new(new(20, 10, 150, 100), 0.9);
    private Scan Next(int seq, int hand = 1, int dpi = 144) =>
        tracker.Track(seq, TimeSpan.FromMilliseconds(seq), FrameRect, dpi, Table,
            new Dictionary<string, long> { ["hand"] = hand, ["clock"] = 1 });

    [Fact]
    public void ScaleByEdges()
    {
        PixelRect client = new(-90, -70, 5, 7);
        Assert.Equal(client, Coordinates.Table(client));
        Assert.Equal(new(-89, -68, 2, 3), Coordinates.Table(client, new(1, 2, 2, 3)));
        // 0.5 -> 0, 3.5 -> 4, 2.5 -> 2.
        var actual = Coordinates.Table(client, new(1, 0, 4, 5), new(10, 10));
        ParityAssert.Equal("095.edges", JsonSerializer.SerializeToElement(new[] { -90, -70, 2, 4 }),
            JsonSerializer.SerializeToElement(new[] { actual.Left, actual.Top, actual.Width, actual.Height }));
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(1, 0)]
    [InlineData(9, 2)]
    [InlineData(0, 1)]
    [InlineData(int.MaxValue, 1)]
    public void RejectInvalidOrCollapsedEdges(int x, int w) =>
        Assert.Throws<ArgumentException>(() => Coordinates.Table(new(0, 0, 2, 2), new(x, 0, w, 10), new(10, 10)));

    [Fact]
    public void StableOnlyAndPeriodicRefresh()
    {
        var first = Next(1);
        Assert.True(first.Full);
        Assert.Empty(first.Regions);
        Assert.Equal<string>(["hand", "clock"], first.Pending);
        var second = Next(2);
        Assert.Equal<string>(["hand", "clock"], second.Refresh);
        Assert.Equal(new Region(new(35, 30, 90, 30), new(-765, 60, 90, 30)), second.Regions["hand"]);
        var third = Next(3, 2);
        Assert.Equal<string>(["hand"], third.Pending);
        Assert.False(third.Regions.ContainsKey("hand"));
        Assert.Empty(third.Refresh);
        var fourth = Next(4, 2);
        Assert.True(fourth.Full);
        Assert.Equal<string>(["hand", "clock"], fourth.Refresh);
        Assert.Equal(first.CalibrationId, fourth.CalibrationId);
    }

    [Fact]
    public void SkipDpiMoveAndOrderInvalidate()
    {
        Next(1);
        Assert.Equal("steam-2", Next(3).CalibrationId);
        var changed = Next(4, dpi: 96);
        Assert.Equal("steam-3", changed.CalibrationId);
        Assert.Empty(changed.Regions);
        var moved = tracker.Track(5, TimeSpan.FromMilliseconds(5), FrameRect with { Left = 1 }, 96, Table,
            new Dictionary<string, long> { ["hand"] = 1, ["clock"] = 1 });
        Assert.Equal("steam-4", moved.CalibrationId);
        Assert.Equal("order", Next(5).Reason);
        Assert.Equal("order", tracker.Track(6, TimeSpan.Zero, FrameRect, 96, Table, null!).Reason);
        Assert.True(Next(6).Full);
    }

    [Fact]
    public void InvalidDomainFrameNeverReachesAnchor()
    {
        Next(1);
        var invalid = new Frame(2, TimeSpan.FromMilliseconds(2), FrameRect, 96, null);
        Assert.Equal("invalid", tracker.Track(invalid, Table, null!).Reason);
        Assert.Empty(Next(3).Regions);
    }

    [Fact]
    public void LossAndUncertaintyClearAll()
    {
        Next(1);
        Next(2);
        var lost = tracker.Track(3, TimeSpan.FromMilliseconds(3), default, 0, null, null!, "lost");
        Assert.Equal("lost", lost.Reason);
        Assert.Null(lost.CalibrationId);
        Assert.Empty(lost.Regions);
        Assert.Equal("order", Next(3).Reason);
        Assert.Empty(Next(4).Regions);
        Assert.Equal("uncertain", tracker.Track(5, TimeSpan.FromSeconds(1), FrameRect, 144, Table,
            new Dictionary<string, long>()).Reason);
    }

    [Theory]
    [InlineData(0.89, 0)]
    [InlineData(double.NaN, 0)]
    [InlineData(1.1, 0)]
    [InlineData(1, -1)]
    [InlineData(1, 51)]
    public void RejectBadAnchor(double score, int x)
    {
        var anchor = new Anchor(new(x, 0, 150, 100), score);
        Assert.Equal("anchor", tracker.Track(1, default, FrameRect, 144, anchor, null!).Reason);
    }
}
