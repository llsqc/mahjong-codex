using MahjongCodex.App.Demo;
using Xunit;

namespace MahjongCodex.App.Tests.Demo.Task209;

public class DeliveryTests
{
    sealed class Clock : IPlaybackTimer
    {
        public event EventHandler? Tick;
        public bool Running;
        public void Start() => Running = true;
        public void Stop() => Running = false;
        public void Advance() => Tick?.Invoke(this, EventArgs.Empty);
    }

    [Fact]
    public async Task PlaysOnlyBundledSyntheticTurns()
    {
        var root = Environment.GetEnvironmentVariable("MAHJONG_DEMO_TEST_ROOT") ??
            Path.GetFullPath("../../../../../../scratch", AppContext.BaseDirectory);
        Assert.Null(DemoStartup.DirectoryFor(Path.Combine(root, "absent")));
        var matches = await DemoLibrary.LoadAsync(DemoStartup.DirectoryFor(root)!, CancellationToken.None);
        var clock = new Clock();
        using var player = new DemoPlayer(matches, clock);
        Assert.Equal(20, player.MatchLabels.Length);
        int hands = 0, turns = 0;
        for (var i = 0; i < matches.Length; i++)
        {
            player.SelectMatch(i);
            Assert.Equal(matches[i].Id, player.Match.Id);
            for (var j = 0; j < matches[i].Hands.Length; j++)
            {
                player.SelectHand(j);
                hands++;
                Assert.Equal(0, player.TurnIndex);
                Assert.False(player.Playing);
                if (player.Last > 0)
                {
                    player.Toggle();
                    clock.Advance();
                    Assert.Equal(1, player.TurnIndex);
                    player.Pause();
                }
                for (var k = 0; k <= player.Last; k++)
                {
                    player.Seek(k);
                    Assert.Equal(matches[i].Hands[j].Turns[k].Seq, player.Turn.Seq);
                    Assert.NotEmpty(player.Frame.Tiles);
                    Assert.Equal(4, player.Frame.Seats.Length);
                    Assert.All(player.Turn.Notes, note => Assert.Equal(player.Turn.Seq, note.Seq));
                    turns++;
                }
                Assert.False(player.CanForward);
                Assert.NotEqual("未知", player.Frame.Settlement);
                Assert.NotEqual("未知", player.Frame.Final);
            }
        }
        Assert.Equal(140, hands);
        Assert.Equal(1498, turns);
        Assert.False(clock.Running);
    }
}
