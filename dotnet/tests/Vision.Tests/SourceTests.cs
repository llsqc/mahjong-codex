using System.Collections.Immutable;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;

namespace MahjongCodex.Vision.Tests;

public class SourceTests
{
    private static readonly WindowInfo Window = new(new(7, 11, 12, 1), Visibility.Visible,
        new(-100, 20, 200, 100), 144, new(-110, 0, 220, 130));

    private sealed class Fake(bool wait = false, bool fail = false, Task? resume = null) : IFrameHandle
    {
        public Size Surface { get; init; } = new(220, 130);
        public int Releases { get; private set; }
        public PixelRect? Crop { get; private set; }
        public async ValueTask<ImmutableArray<byte>?> CopyBgrAsync(PixelRect local, CancellationToken token)
        {
            Crop = local;
            if (wait) await Task.Delay(Timeout.Infinite, token);
            if (resume != null) await resume.WaitAsync(token);
            if (fail) throw new InvalidOperationException();
            return null;
        }
        public void Dispose() => Releases++;
    }

    [Fact]
    public async Task NewestOwnsSlotAndStamp()
    {
        var clock = new ManualClock();
        await using var source = new LatestFrameSource(Window.Id, clock, new(10, 10, 50, 30), new(100, 50));
        IFrameSource port = source;
        var first = new Fake();
        var second = new Fake();
        source.Publish(Window, Window, first);
        clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        source.Publish(Window, Window, second);
        Assert.Equal(1, first.Releases);
        Assert.Null(first.Crop);
        clock.AdvanceBy(TimeSpan.FromSeconds(1));
        var result = Assert.IsType<Frame>(await port.ReadAsync(default));
        Assert.Equal(2, result.Seq);
        Assert.Equal(TimeSpan.FromMilliseconds(16), result.Captured);
        Assert.Equal(new PixelRect(-80, 40, 100, 60), result.Rect);
        Assert.Equal(144, result.Dpi);
        Assert.Equal(new PixelRect(30, 40, 100, 60), second.Crop);
        Assert.Equal(1, second.Releases);
        Assert.False(result.Valid);
        Assert.Equal("black", source.LastFailure);
    }

    [Theory]
    [InlineData(Visibility.Unknown, "uncertain")]
    [InlineData(Visibility.Hidden, "hidden")]
    [InlineData(Visibility.Minimized, "minimized")]
    [InlineData(Visibility.Occluded, "occluded")]
    [InlineData(Visibility.Lost, "lost")]
    [InlineData(Visibility.Visible, "identity")]
    public async Task RecheckBeforeCopy(Visibility state, string reason)
    {
        await using var source = new LatestFrameSource(Window.Id, new ManualClock());
        var handle = new Fake();
        var after = state == Visibility.Visible
            ? Window with { Id = Window.Id with { Process = 22 } }
            : Window with { State = state };
        source.Publish(Window, after, handle);
        Assert.Null(await source.ReadAsync(default));
        Assert.Equal(reason, source.LastFailure);
        Assert.Null(handle.Crop);
        Assert.Equal(1, handle.Releases);
        var next = new Fake();
        source.Publish(Window, Window, next);
        var resumed = await source.ReadAsync(default);
        Assert.Equal(reason is "lost" or "identity", resumed == null);
        Assert.Equal(1, next.Releases);
    }

    [Fact]
    public async Task PauseSurvivesReplacement()
    {
        await using var source = new LatestFrameSource(Window.Id, new ManualClock());
        var stale = new Fake();
        var recovered = new Fake();
        source.Publish(Window, Window, stale);
        source.Publish(Window, Window with { State = Visibility.Occluded }, null);
        source.Publish(Window, Window, recovered);
        Assert.Equal(1, stale.Releases);
        Assert.Null(await source.ReadAsync(default));
        Assert.Equal("occluded", source.LastFailure);
        Assert.Null(recovered.Crop);
        Assert.Equal(3, (await source.ReadAsync(default))!.Seq);
        Assert.Equal(1, recovered.Releases);
    }

    [Fact]
    public async Task GeometryMustMatchUniquely()
    {
        await using var source = new LatestFrameSource(Window.Id, new ManualClock());
        foreach (var window in new[] { Window with { Dpi = 0 }, Window with { Outer = new(-109, 0, 220, 130) },
            Window with { Extended = null }, Window with { Extended = new(0, 0, 220, 130) } })
        {
            var fake = new Fake();
            source.Publish(window, window, fake);
            Assert.Null(await source.ReadAsync(default));
            Assert.Equal("geometry", source.LastFailure);
            Assert.Null(fake.Crop);
            Assert.Equal(1, fake.Releases);
        }
        source.Publish(Window, Window with { Dpi = 96 }, null);
        Assert.Null(await source.ReadAsync(default));
        Assert.Equal("changed", source.LastFailure);
    }

    [Fact]
    public async Task CancelWaitAndCopyThenReadAgain()
    {
        await using var source = new LatestFrameSource(Window.Id, new ManualClock());
        using var idle = new CancellationTokenSource();
        var waiting = source.ReadAsync(idle.Token).AsTask();
        idle.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        var active = new Fake(wait: true);
        source.Publish(Window, Window, active);
        using var caller = new CancellationTokenSource();
        var reading = source.ReadAsync(caller.Token).AsTask();
        Assert.NotNull(active.Crop);
        caller.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reading);
        Assert.Equal(1, active.Releases);
        var broken = new Fake(fail: true);
        source.Publish(Window, Window, broken);
        await Assert.ThrowsAsync<InvalidOperationException>(() => source.ReadAsync(default).AsTask());
        Assert.Equal(1, broken.Releases);
    }

    [Fact]
    public async Task LostDuringCopySuppressesResult()
    {
        await using var source = new LatestFrameSource(Window.Id, new ManualClock());
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var active = new Fake(resume: resume.Task);
        source.Publish(Window, Window, active);
        var reading = source.ReadAsync(default).AsTask();
        Assert.NotNull(active.Crop);
        source.Publish(Window, Window with { State = Visibility.Lost }, null);
        resume.SetResult();
        Assert.Null(await reading);
        Assert.Equal("lost", source.LastFailure);
        Assert.Equal(1, active.Releases);
    }

    [Fact]
    public async Task CloseWithoutReader()
    {
        var source = new LatestFrameSource(Window.Id, new ManualClock());
        var queued = new Fake();
        source.Publish(Window, Window, queued);
        await source.DisposeAsync();
        Assert.Equal(1, queued.Releases);
        Assert.Null(queued.Crop);
    }

    [Fact]
    public async Task ShutdownDrainsActiveQueuedAndLate()
    {
        var source = new LatestFrameSource(Window.Id, new ManualClock());
        var active = new Fake(wait: true);
        var queued = new Fake();
        var late = new Fake();
        source.Publish(Window, Window, active);
        var reading = source.ReadAsync(default).AsTask();
        Assert.NotNull(active.Crop);
        source.Publish(Window, Window, queued);
        await source.DisposeAsync();
        Assert.Null(await reading);
        source.Publish(Window, Window, late);
        await source.DisposeAsync();
        Assert.Null(await source.ReadAsync(default));
        Assert.All(new[] { active, queued, late }, f => Assert.Equal(1, f.Releases));
        Assert.Null(queued.Crop);
        Assert.Null(late.Crop);
    }

    [Fact]
    public async Task ClosingWakesIdleReader()
    {
        var source = new LatestFrameSource(Window.Id, new ManualClock());
        var waiting = source.ReadAsync(default).AsTask();
        await source.DisposeAsync();
        Assert.Null(await waiting);
    }

    [Fact]
    public void NoLogOrFileAdapterDependency()
    {
        var dependencies = typeof(LatestFrameSource).Assembly.GetReferencedAssemblies();
        Assert.DoesNotContain(dependencies, a => a.Name!.StartsWith("MahjongCodex.") &&
            a.Name != "MahjongCodex.Domain" || a.Name.StartsWith("System.IO"));
    }
}
