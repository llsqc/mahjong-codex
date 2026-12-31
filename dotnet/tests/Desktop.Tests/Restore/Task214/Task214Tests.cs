using System.Windows.Input;
using MahjongCodex.Desktop.History;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using Xunit;

namespace MahjongCodex.Desktop.Tests.Restore.Task214;

public class Task214Tests
{
    sealed class Recorder : ICommand
    {
        public List<object?> Calls { get; } = [];
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => Calls.Add(parameter);
        public event EventHandler? CanExecuteChanged { add { } remove { } }
    }

    static readonly HistoryEntry First = new(new(1, "hidden-a", 2), TableSourceKind.AkagiLog,
        State.FromJson("""
            {"match_format":"east_only","round_wind":"E","round_number":1,"honba":0,"sticks":0,
             "self":0,"dealer":1,"scores":[25000,25000,25000,25000],
             "hand":["1m","2m","3m","4m","0p","5p","6p","7p","8p","1s","2s","3s","4s","5s"],
             "draw":"5s","discards":[[],[],[],[]],"melds":[[],[],[],[]],"dora_indicators":[]}
            """),
        MahjongCodex.Domain.Action.FromJson("""{"id":"a","kind":"discard","tsumogiri":false,"tile":"1m"}"""),
        AdviceSource.Cloud, "保留赤五",
        MahjongCodex.Domain.Action.FromJson("""{"id":"b","kind":"discard","tsumogiri":false,"tile":"0p"}"""));
    static readonly HistoryEntry Second = new(new(1, "hidden-b", 2), TableSourceKind.SteamVision);
    static readonly DemoStatus Demo = new("合成甲", "东一局", 2, "流局", "甲 27000", false, "self",
        "参考甲", "建议甲", "动作甲", "批注甲");
    static readonly DisplaySnapshot Snapshot = new()
    {
        History = [First with { Key = First.Key with { Turn = 6 } }, Second, First],
        SelectedHistory = First.Key, Demo = Demo
    };

    [Fact]
    public void GroupOrderAndCommandsKeepFullIdentity()
    {
        var select = new Recorder();
        var demo = new Recorder();
        var vm = new HistoryViewModel(new(SelectHistory: select, DemoCommand: demo));
        vm.Present(Snapshot);
        Assert.Equal(2, vm.Groups.Length);
        Assert.Equal(new long[] { 2, 6 }, vm.Groups[0].Rows.Select(r => r.Key.Turn));
        Assert.Contains("批注甲", vm.Annotation);
        vm.Choose(vm.Groups[1].Rows[0]);
        Assert.Equal(Second.Key, Assert.Single(select.Calls));
        Assert.Empty(vm.Annotation);
        Assert.Empty(vm.Current!.Detail.Hand);
        Assert.Empty(demo.Calls);
        vm.Home!.Execute("home");
        Assert.Equal("home", Assert.Single(demo.Calls));
    }

    [Fact]
    public void PlaybackResultsRefreshEvenForUnchangedHistory()
    {
        var vm = new HistoryViewModel(new());
        vm.Present(Snapshot);
        Assert.Contains("东一局", vm.Title);
        Assert.Contains("流局", vm.Result);
        Assert.Contains("27000", vm.Result);
        var row = vm.Current!;
        Assert.Equal(14, row.Detail.Hand.Length);
        Assert.Contains("打 赤五筒", row.Detail.Played);
        Assert.Contains("模拟", row.Detail.Origin);
        Assert.DoesNotContain("日志", row.Detail.Heading);
        Assert.Equal("保留赤五", row.Detail.Reason);
        vm.Present(Snapshot with { SelectedHistory = Second.Key,
            Demo = new("合成甲", "东二局", 2, null, null, true, "other") });
        Assert.Contains("东二局", vm.Title);
        Assert.DoesNotContain("流局", vm.Result);
        Assert.DoesNotContain("27000", vm.Result);
        Assert.Contains("未知", vm.Result);
        Assert.Empty(vm.Annotation);
        Assert.Equal("未记录", vm.Current!.Detail.Reason);
        Assert.Equal("未记录", vm.Current.Detail.Played);
    }

    [Fact]
    public void MissingSelectionAndMatchChangeClearDetails()
    {
        var vm = new HistoryViewModel(new());
        vm.Present(Snapshot);
        vm.Present(Snapshot with { SelectedHistory = null });
        Assert.Null(vm.Current);
        Assert.Empty(vm.Annotation);
        vm.Present(Snapshot with { History = [Second], Demo = Demo with { MatchTitle = "合成乙" } });
        Assert.Null(vm.Current);
        Assert.Single(vm.Groups);
        Assert.Empty(vm.Annotation);
        vm.Present(Snapshot with { Demo = null });
        Assert.Empty(vm.Result);
        Assert.Contains("Akagi 日志", vm.Current!.Detail.Heading);
        Assert.Equal("Codex", vm.Current.Detail.Origin);
    }

    [Fact]
    public void OnlyMatchingTurnGetsSanitizedNotesAndInlineHand()
    {
        var vm = new HistoryViewModel(new());
        vm.Present(Snapshot with { Demo = Demo with { TurnNumber = 6 } });
        Assert.Empty(vm.Annotation);
        vm.Present(Snapshot with { Demo = Demo with { Explanation = "x@y" } });
        Assert.DoesNotContain("x@y", vm.Annotation);
        Assert.Contains("参考甲", vm.Annotation);
        Assert.Contains("建议甲", vm.Annotation);
        Assert.Contains("动作甲", vm.Annotation);
        var selection = new SelectedReview(vm.Current!, vm.Annotation);
        var converter = new SelectedReviewConverter();
        Assert.Same(selection, converter.Convert([vm.Current!, selection], typeof(object), "", null!));
        Assert.Null(converter.Convert([vm.Groups[1].Rows[0], selection], typeof(object), "", null!));
    }
}
