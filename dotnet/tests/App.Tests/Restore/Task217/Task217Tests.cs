using MahjongCodex.App.Demo;
using MahjongCodex.App.IntegratedDemo;
using MahjongCodex.Domain;
using Xunit;

namespace MahjongCodex.App.Tests.Restore.Task217;

public class Task217Tests
{
    private sealed class Clock : IClock { public TimeSpan Now => TimeSpan.FromSeconds(1); }

    [Fact]
    public async Task SeparateExerciseDoesNotReplaceRecordedTurn()
    {
        var matches = await DemoLibrary.LoadAsync(Path.GetFullPath("../../../../../../scratch/demo-v1", AppContext.BaseDirectory), default);
        var clock = new Clock();
        using var c = new DemoController(matches, clock);
        var first = Preview.ForPanel(c.Current, clock.Now);
        Assert.True(first.IsPlayback);
        Assert.False(first.Live || first.Ready);
        Assert.NotEmpty(first.Turn!.Candidates!.Value);
        Assert.All(first.Turn.Candidates.Value, row => Assert.All(row.Risks!.Value,
            risk => Assert.Contains(risk.Text, new[] { "现物", "低危", "中危", "高危" })));
        c.Commands.DemoCommand!.Execute("call");
        var call = Preview.ForPanel(c.Current, clock.Now);
        Assert.Null(c.Current.Turn);
        Assert.Equal("独立鸣牌练习", call.Demo!.HandLabel);
        Assert.Equal(2, call.Turn!.Legal.Actions.Length);
        Assert.False(call.Live || call.Ready);
        var action = call.Turn.Legal.Actions[0];
        c.Commands.SelectTrial!.Execute(new MahjongCodex.Desktop.Presentation.TrialSelection(call.Turn.Key, action));
        Assert.Equal(action.Id, Preview.ForPanel(c.Current, clock.Now).Trial!.Action.Id);
        Assert.Null(c.Current.Turn);
        foreach (var kind in new[] { "chi", "pon", "daiminkan" })
        {
            c.Commands.DemoCommand.Execute(kind);
            var sample = Preview.ForPanel(c.Current, clock.Now);
            Assert.Null(sample.Trial);
            Assert.Equal(kind, sample.Turn!.Legal.Actions[0].Kind);
            Assert.All(sample.Turn.Legal.Actions, sample.Position!.ValidateAction);
        }
        c.Commands.DemoCommand.Execute("other");
        Assert.Null(Preview.ForPanel(c.Current, clock.Now).Turn);
    }
}
