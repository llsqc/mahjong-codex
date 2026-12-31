using System.Collections.Immutable;
using System.Text.Json;
using System.Windows.Input;
using MahjongCodex.Desktop.History;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;
using GameAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.Desktop.Tests.V31.Task205;

public class Task205Tests
{
    sealed class Recorder : ICommand
    {
        public List<object?> Calls { get; } = [];
        public bool Enabled { get; set; } = true;
        public System.Action? Callback { get; set; }
        public bool CanExecute(object? parameter) => Enabled;
        public void Execute(object? parameter)
        {
            Calls.Add(parameter);
            Callback?.Invoke();
        }
        public event EventHandler? CanExecuteChanged { add { } remove { } }
    }

    static readonly GameAction Red = GameAction.FromJson("""{"id":"a","kind":"discard","tile":"0p","tsumogiri":false}""");
    static readonly GameAction Five = GameAction.FromJson("""{"id":"b","kind":"discard","tile":"5p","tsumogiri":false}""");
    static readonly State Hand = State.FromJson("""
        {"match_format":"hanchan","round_wind":"E","round_number":1,"honba":1,"sticks":0,
         "self":0,"dealer":1,"scores":[25000,25000,25000,25000],
         "hand":["1m","2m","3m","4m","0p","5p","6p","7p","8p","1s","2s","3s","4s","5s"],
         "draw":"5s","discards":[[],[],[],[]],"melds":[[],[],[],[]],"dora_indicators":[]}
        """);
    static HistoryEntry Entry(long turn, string hand = "m1-h1", long generation = 1) =>
        new(new(generation, hand, turn), TableSourceKind.AkagiLog, Hand, Red, AdviceSource.Cloud, "保留两面", Five);

    static DisplaySnapshot Data(params HistoryEntry[] rows) => new() { History = [.. rows] };

    [Fact]
    public void GroupByMatchHandAndGenerationAndStayWithinHand()
    {
        var select = new Recorder();
        var other = new Recorder();
        var vm = new HistoryViewModel(new(other, other, other, other, other, other, other, select, other));
        var data = Data(Entry(6), Entry(2), Entry(6, "m1-h2"), Entry(6, "m2-h1"), Entry(6, generation: 2));
        vm.Present(data);
        Assert.Equal(4, vm.Groups.Length);
        Assert.Null(vm.Neighbor(-1));
        Assert.Equal(2, vm.Current!.Key.Turn);
        vm.Choose(vm.Neighbor(1));
        Assert.Null(vm.Neighbor(1));
        vm.Choose(vm.Neighbor(-1));
        vm.Choose(vm.Groups[1].Rows[0]);
        Assert.Null(vm.Neighbor(-1));
        Assert.Null(vm.Neighbor(1));
        Assert.Equal(new object[] { Entry(6).Key, Entry(2).Key, Entry(6, "m1-h2").Key }, select.Calls);
        vm.Present(data with { SelectedHistory = Entry(6, generation: 2).Key });
        Assert.Equal(2, vm.Current!.Key.Generation);
        Assert.Empty(other.Calls);
        Assert.Equal(3, select.Calls.Count);
    }

    [Fact]
    public void ReflowRefreshAndLiveRevocationKeepStableHistoryWithoutDispatch()
    {
        var select = new Recorder();
        var vm = new HistoryViewModel(new(SelectHistory: select));
        var data = Data(Entry(3), Entry(7)) with { SelectedHistory = Entry(7).Key, Live = true, Position = Hand };
        vm.Present(data);
        Assert.True(HistoryViewModel.IsNarrow(679.9));
        Assert.False(HistoryViewModel.IsNarrow(680));
        vm.Present(data.Revoke());
        vm.Present(Data(Entry(7) with { Reason = "更新" }, Entry(3)));
        Assert.Equal(Entry(7).Key, vm.Current!.Key);
        Assert.Equal("更新", vm.Current.Detail.Reason);
        Assert.Empty(select.Calls);
        vm.Present(new());
        Assert.Null(vm.Current);
        Assert.Empty(vm.Groups);
        Assert.Equal("暂无可复盘的牌局", vm.Status);
    }

    [Fact]
    public void HistoricalDetailsUseOnlyOwnHandAndVerifiedMoves()
    {
        var vm = new HistoryViewModel(new());
        vm.Present(Data(Entry(6)));
        var d = vm.Current!.Detail;
        Assert.Contains("半庄战 · 东一局 · 1 本场", d.Heading);
        Assert.Contains("含摸牌 五索", d.HandLabel);
        Assert.Equal(14, d.Hand.Length);
        Assert.DoesNotContain("m1-h1", JsonSerializer.Serialize(d));
        ParityAssert.Equal("history.red", JsonSerializer.SerializeToElement(
            new[] { "打 赤五筒 手切", "Codex", "保留两面", "打 五筒 手切", "动作不同" }),
            JsonSerializer.SerializeToElement(new[] { d.Recommendation, d.Origin, d.Reason, d.Played, d.Difference }));
        Assert.False(vm.CanSelect);
    }

    [Fact]
    public void MissingEvidenceNeverBorrowsLiveOrPreviousData()
    {
        var vm = new HistoryViewModel(new());
        vm.Present(Data(Entry(2)));
        vm.Present(Data(new HistoryEntry(Entry(3).Key, TableSourceKind.SteamVision)) with { Position = Hand, Live = true });
        var d = vm.Current!.Detail;
        Assert.Empty(d.Hand);
        Assert.Contains("Steam 视觉", d.Heading);
        Assert.Equal("未记录", d.Played);
        Assert.Equal("未记录", d.Recommendation);
        Assert.Equal("未记录", d.Reason);
        Assert.Contains("无法比较", d.Difference);
        Assert.Contains("记录不完整", vm.Current.Label);
        vm.Present(Data(Entry(2) with { Played = null, Reason = null, Evidence = new(Five, Reason: "不匹配") }));
        Assert.Equal("未记录", vm.Current!.Detail.Reason);
        Assert.Equal("未记录", vm.Current.Detail.Played);
    }

    [Fact]
    public void CompareCallsByMoveAndPreserveConsumedTiles()
    {
        var a = GameAction.FromJson("""{"id":"a","kind":"pon","tile":"5p","target":3,"consumed":["0p","5p"]}""");
        var b = GameAction.FromJson("""{"id":"b","kind":"pon","tile":"5p","target":3,"consumed":["5p","0p"]}""");
        var vm = new HistoryViewModel(new());
        vm.Present(Data(Entry(2) with { Position = null, Recommended = a, Played = b, Reason = null,
            Evidence = new(a, Reason: "合成理由"), Origin = AdviceSource.Akagi }));
        var d = vm.Current!.Detail;
        Assert.Equal("动作相同", d.Difference);
        Assert.Contains("使用 赤五筒、五筒", d.Recommendation);
        Assert.Equal("合成理由", d.Reason);
        Assert.Equal("Akagi", d.Origin);
    }

    [Fact]
    public void InvalidDuplicateOrAbsentKeyClearsDetail()
    {
        var vm = new HistoryViewModel(new());
        vm.Present(Data(Entry(1)));
        vm.Present(Data(Entry(1), Entry(1) with { Played = Red }));
        Assert.Null(vm.Current);
        Assert.Contains("不完整", vm.Status);
        vm.Present(Data(Entry(0)));
        Assert.Empty(vm.Groups);
        vm.Present(Data(Entry(1)) with { SelectedHistory = Entry(1, generation: 2).Key });
        Assert.Null(vm.Current);
        Assert.Contains("此局无记录", vm.Status);
        vm.Present(new() { History = default(ImmutableArray<HistoryEntry>) });
        Assert.Empty(vm.Groups);
    }

    [Fact]
    public void StaleDisabledAndReentrantSelectionsCannotReviveClearedData()
    {
        var select = new Recorder { Enabled = false };
        var vm = new HistoryViewModel(new(SelectHistory: select));
        vm.Present(Data(Entry(1), Entry(2)));
        var stale = vm.Neighbor(1);
        vm.Choose(stale);
        Assert.Equal(1, vm.Current!.Key.Turn);
        vm.Present(Data(Entry(1), Entry(2)));
        select.Enabled = true;
        vm.Choose(stale);
        Assert.Empty(select.Calls);
        select.Callback = () => vm.Present(new());
        vm.Choose(vm.Neighbor(1));
        Assert.Single(select.Calls);
        Assert.Null(vm.Current);
    }

    [Theory]
    [InlineData("a@b")]
    [InlineData("a/b")]
    [InlineData(@"a\b")]
    public void DisplayLabelsExcludeOpaqueKeysAndUnsafeReasonTokens(string marker)
    {
        var vm = new HistoryViewModel(new());
        vm.Present(Data(Entry(1, marker) with { Reason = marker }));
        Assert.DoesNotContain(marker, vm.Current!.ToString());
        Assert.DoesNotContain(marker, vm.Group!.ToString());
        Assert.Equal("未记录", vm.Current.Detail.Reason);
    }
}
