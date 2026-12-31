using System.Windows;
using System.Windows.Media;
using MahjongCodex.Desktop.Theme;
using MahjongCodex.Desktop.Comparison;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using Xunit;
using GameAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.Desktop.Tests.Restore.Task215;

public class Task215Tests
{
    private static readonly DecisionKey Key = new(new(TableSourceKind.AkagiLog, 9), "synthetic/4");
    private static readonly TimeSpan Now = TimeSpan.FromSeconds(1);
    private static readonly GameAction[] Moves = new[] { "1m", "2m", "3m", "0s", "9p" }
        .Select(tile => GameAction.FromJson($$"""{"id":"{{tile}}","kind":"discard","tile":"{{tile}}","tsumogiri":false}""")).ToArray();
    private static readonly Suggestion Pick = new(Key, Moves[3], AdviceSource.Cloud, Now, "保留搭子", ReferenceSource.BotReaction);
    private static readonly Suggestion Second = new(Key, Moves[1], AdviceSource.Akagi, Now, "保留赤牌", ReferenceSource.BotReaction);
    private static readonly DisplayTurn Turn = new(Key, Now + Now, new([.. Moves], true, []), true, Pick, Pick, Second,
        [new(Moves[3], 0, 5, [new(new("3s"), 2), new(new("6s"), 3)],
            [new(Opponent.Upper, "高危", null, "无筋"), new(Opponent.Across, "现物")]),
         new(Moves[4], 1, 0, [], Reason: "候选理由")], ChoiceReason: "速度优先");

    private static DisplaySnapshot Sample() => new()
    {
        Session = Key.Session, Sync = SyncStatus.Synchronized, Connected = true, Focused = true,
        TargetConfirmed = true, Live = true, Turn = Turn, Demo = new("合成", "东一", 4, null, null, false, "self"),
        Position = State.FromJson("""
        {"match_format":"east_only","round_wind":"E","round_number":1,"honba":0,"sticks":0,
         "self":1,"dealer":1,"scores":[25000,25000,25000,25000],"riichi":[true,false,null,false],
         "hand":["1m","2m","3m","0s","9p","5m","6p","7p","8p","1s","2s","3s","4s","5s"],
         "draw":"5s","discards":[["7z","0p"],[],[],["1z"]],"melds":[[],[],[],[]],"dora_indicators":[]}
        """)
    };

    private static ComparisonModel Model(DisplaySnapshot snapshot) => ComparisonModel.FromPublished(snapshot, new())!;

    [Fact]
    public void PrimaryAndSplitUseCheckedActions()
    {
        var model = Model(Sample());
        Assert.Equal("打出 赤五索", model.ActionText);
        Assert.Contains("模拟", model.Subtitle);
        Assert.Equal("听牌 · 0 向听", model.Focus!.After);
        Assert.Equal("2 种 · 5 张", model.Focus.Count);
        Assert.Equal("6s", model.Focus.Outs[1].Tile.Code);
        Assert.True(model.Split);
        Assert.Contains("速度优先", model.ChoiceReason);
        Assert.Equal("保留搭子", model.Note);
        Assert.Equal("与 Akagi 一致", Model(Sample() with { Turn = Turn with { Akagi = Second with { Action = Pick.Action } } }).Badge);
    }

    [Fact]
    public void SeatsFollowSelfAndRiichi()
    {
        var model = Model(Sample());
        Assert.Equal("上家 ⚑", model.Watch.Header);
        Assert.Equal(3, model.Watch.Bars);
        Assert.Equal("0p", model.Watch.Tiles[1].Code);
        Assert.Contains("无筋", model.Watch.Evidence);
        Assert.Equal(0, model.Seats[1].Bars);
        Assert.Equal("下家 ?", model.Seats[2].Header);
        Assert.Equal(-1, model.Seats[2].Bars);
    }

    [Fact]
    public void TrialOutsideFirstThreeStaysVisibleWithoutReplacingAdvice()
    {
        var original = Model(Sample());
        var trial = Model(Sample() with { Trial = new(Key, Moves[4]) });
        Assert.Equal(5, trial.Candidates(true).Count());
        Assert.Equal(3, trial.Candidates(false).Count());
        Assert.True(trial.Candidates(false).First().Primary);
        Assert.True(trial.Candidates(false).Last().Selected);
        Assert.Equal("试打 九筒", trial.ActionText);
        Assert.Equal("候选理由", trial.Note);
        Assert.Equal("无进张", trial.Focus!.EmptyOuts);
        Assert.Equal(original.Primary, trial.Primary);
        Assert.Same(Pick, Turn.Primary);
    }

    [Fact]
    public void WithoutPrimaryNoCandidateRiskIsImplied()
    {
        var model = Model(Sample() with { Turn = Turn with { Primary = null, Legal = new([Pick.Action], true, []) } });
        Assert.Null(model.Focus);
        Assert.Equal("建议未知", model.ActionText);
        Assert.Equal("未知", model.Watch.Level);
        Assert.Equal("高危", model.Rows[0].Risks[0].Level);
    }

    [Fact]
    public void MissingAndAmbiguousFactsAreUnknown()
    {
        var model = Model(Sample() with { Turn = Turn with { Candidates = [new(Pick.Action, 1), new(Pick.Action, 0)] } });
        Assert.Equal("未知", model.Focus!.After);
        Assert.Equal("未知", model.Focus.Count);
        Assert.Equal("未知", model.Focus.EmptyOuts);
        Assert.All(model.Seats, seat => Assert.Equal("未知", seat.Level));
    }

    [Fact]
    public void StaleTrialAndExpiredTurnAreCleared()
    {
        var stale = Sample() with { Trial = new(new(Key.Session, "synthetic/3"), Moves[4]) };
        Assert.False(Model(stale).Trial);
        Assert.Null(ComparisonModel.Create(stale, Turn.Deadline, new()));
        Assert.Null(ComparisonModel.FromPublished(stale.Revoke(), new()));
        Assert.Null(ComparisonModel.FromPublished(stale with { Connected = false }, new()));
    }

    private static IEnumerable<TileFace> Faces(DependencyObject root)
    {
        if (root is TileFace face) yield return face;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var child in Faces(VisualTreeHelper.GetChild(root, i))) yield return child;
    }

    [Fact]
    public void DetachedCardsLoadAndResetWithoutWindow()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var view = new ComparisonView(new());
                view.Present(Sample() with { Turn = Turn with { Akagi = null } });
                // Let template bindings settle without creating a Window or a presentation source.
                for (var pass = 0; pass < 2; pass++)
                {
                    view.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
                    view.Measure(new Size(1140, double.PositiveInfinity));
                    view.Arrange(new Rect(0, 0, 1140, view.DesiredSize.Height));
                }
                var left = (System.Windows.Controls.Border)view.FindName("LeftCard");
                var right = (System.Windows.Controls.Border)view.FindName("RightCard");
                Assert.Equal(new[] { "0s", "3s", "6s" }, Faces(left).Select(f => f.Tile?.Code));
                Assert.Equal(new[] { "0s", "1m", "2m", "7z", "0p" }, Faces(right).Select(f => f.Tile?.Code));
                Assert.InRange(left.ActualWidth, 491, 493);
                Assert.InRange(right.ActualWidth, 631, 633);
                Assert.Equal(left.ActualHeight, right.ActualHeight);
                Assert.InRange(right.ActualHeight, 380, 420);
                view.Measure(new System.Windows.Size(762, double.PositiveInfinity));
                view.Arrange(new System.Windows.Rect(0, 0, 762, view.DesiredSize.Height));
                Assert.Equal(762, left.ActualWidth);
                Assert.Equal(1, System.Windows.Controls.Grid.GetRow(right));
                var list = (System.Windows.Controls.ItemsControl)view.FindName("Candidates");
                Assert.Equal(3, list.Items.Count);
                var toggle = (System.Windows.Controls.Primitives.ToggleButton)view.FindName("AllRows");
                toggle.IsChecked = true;
                view.Present(Sample());
                Assert.Equal(5, list.Items.Count);
                view.Present(Sample() with { Demo = Sample().Demo! with { TurnNumber = 5 } });
                Assert.Equal(3, list.Items.Count);
                view.Present(Sample() with { Demo = Sample().Demo! with { Mode = "other" } });
                Assert.Empty(list.Items);
                Assert.Null(view.DataContext);
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(error);
    }
}
