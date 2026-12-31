using System.Text.Json;
using MahjongCodex.Desktop.Comparison;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;
using GameAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.Desktop.Tests.V31.Task203;

public class Task203Tests
{
    static readonly DecisionKey Key = new(new(TableSourceKind.AkagiLog, 3), "demo/1/2");
    static readonly TimeSpan Now = TimeSpan.FromSeconds(2);
    static readonly GameAction Red = GameAction.FromJson("""{"id":"r","kind":"discard","tile":"0m","tsumogiri":false}""");
    static readonly GameAction Five = GameAction.FromJson("""{"id":"f","kind":"discard","tile":"5m","tsumogiri":false}""");
    static readonly GameAction Pass = GameAction.FromJson("""{"id":"p","kind":"pass"}""");
    static readonly Suggestion Cloud = new(Key, Red, AdviceSource.Cloud, Now, "保留两面", ReferenceSource.BotReaction);
    static readonly Suggestion Ref = new(Key, Five, AdviceSource.Akagi, Now, "保留赤牌", ReferenceSource.BotReaction);
    static readonly DisplayTurn Turn = new(Key, Now + Now, new([Red, Five], true, []), true, Cloud, Cloud,
        Candidates: [new(Five, 1, 0, []), new(Red, 0, 4, [new(new("1s"), 3), new(new("2s"), 1)],
            [new(Opponent.Lower, "高危", null, "无现物", "偏高"), new(Opponent.Upper, "低危", false, "筋")],
            "3900–7700", "保二", "听牌")], ChoiceReason: "速度优先");

    static DisplaySnapshot Live(string flags = "false,null,true,null") => new()
    {
        Session = Key.Session, Sync = SyncStatus.Synchronized, Focused = true, Connected = true,
        Live = true, TargetConfirmed = true, Sequence = 4, Turn = Turn,
        Position = State.FromJson($$"""
        {"match_format":"east_only","round_wind":"E","round_number":1,"honba":0,"sticks":0,
         "self":2,"dealer":1,"scores":[25000,25000,25000,25000],"riichi":[{{flags}}],
         "hand":["1m","2m","3m","4m","0m","5m","6p","7p","8p","1s","2s","3s","4s","5s"],
         "draw":"5s","discards":[["7z"],["1z"],[],["0p"]],"melds":[[],[],[],[]],"dora_indicators":[]}
        """)
    };

    static ComparisonModel Model(DisplayTurn turn) =>
        ComparisonModel.FromPublished(Live() with { Turn = turn }, new())!;

    [Fact]
    public void ThreeSeatsAndCandidateDetails()
    {
        var view = Model(Turn);
        Assert.False(view.Detailed);
        var focus = view.Focus!;
        Assert.Same(view.Rows[0], focus);
        Assert.Equal("向听 0　未见进张上限 4 张", focus.Metrics);
        Assert.Equal("进张 2 种　一索 × 3、二索 × 1", focus.Improvements);
        Assert.Equal("打点范围 3900–7700　顺位目标 保二", focus.Goal);
        Assert.Equal("听牌", focus.Reason);
        ParityAssert.Equal("task203.seats",
            JsonSerializer.SerializeToElement(new[] {
                new[] { "上家", "未立直", "低危", "依据 筋", "牌河 东" },
                new[] { "对家", "未立直", "未知", "依据 未知", "牌河 中" },
                new[] { "下家", "立直未知", "高危（估计 偏高）", "依据 无现物", "牌河 赤五筒" }
            }), JsonSerializer.SerializeToElement(focus.Risks.Select(r =>
                new[] { r.Seat, r.Riichi, r.Risk, r.Evidence, r.River })));
    }

    [Theory]
    [InlineData("null,true,false,false", 0)]
    [InlineData("true,null,false,false", 1)]
    [InlineData("null,null,false,true", 2)]
    public void RiichiExpands(string flags, int index)
    {
        var view = ComparisonModel.Create(Live(flags), Now, new())!;
        Assert.True(view.Detailed);
        Assert.Equal("立直", view.Focus!.Risks[index].Riichi);
    }

    [Fact]
    public void TrialIsScopedAndReversible()
    {
        var first = Model(Turn);
        var trial = Live() with { Trial = first.Rows[1].Selection };
        var view = ComparisonModel.FromPublished(trial, new())!;
        Assert.True(view.Trial);
        Assert.Equal(first.Primary, view.Primary);
        Assert.True(view.Rows[0].Primary);
        Assert.Same(Five, view.Focus!.Selection.Action);
        Assert.Equal("无进张", view.Focus.Improvements);
        Assert.Contains("0 张", view.Focus.Metrics);
        foreach (var value in new TrialSelection?[] { null, new(Key, Pass), new(new(Key.Session, "demo/1/3"), Five) })
        {
            var restored = ComparisonModel.FromPublished(trial with { Trial = value }, new())!;
            Assert.False(restored.Trial);
            Assert.True(restored.Focus!.Primary);
        }
    }

    [Fact]
    public void PairExplainsBothMovesAndChoice()
    {
        var view = Model(Turn with { Akagi = Ref });
        Assert.True(view.Detailed);
        Assert.Equal("同巡分歧", view.Agreement);
        Assert.Equal("Codex · 打 赤五万 · 手切　理由 保留两面", view.Codex);
        Assert.Equal("Akagi · 打 五万 · 手切　理由 保留赤牌", view.Akagi);
        Assert.Contains("速度优先", view.ChoiceReason);
        var same = Model(Turn with { Akagi = Ref with { Action = Red, Reason = null } });
        Assert.Equal("同巡一致", same.Agreement);
        Assert.Contains("理由 未知", same.Akagi);
        Assert.False(same.Detailed);
    }

    [Fact]
    public void InvalidPairHasNoComparison()
    {
        foreach (var other in new Suggestion?[] {
            null, Ref with { Key = new(Key.Session, "demo/1/3") },
            Ref with { Key = new(new(TableSourceKind.AkagiLog, 4), Key.DecisionId) },
            Ref with { Action = Pass }, Ref with { Reference = null }, Ref with { Source = AdviceSource.Cloud },
            Ref with { VerifiedAt = Turn.Deadline }, Ref with { Reference = ReferenceSource.LocalWorker },
            Ref with { Action = GameAction.FromJson(Five.ToJson().Replace("false", "true")) }
        })
        {
            var view = Model(Turn with { Akagi = other });
            Assert.False(view.Detailed);
            Assert.Null(view.Agreement);
            Assert.Null(view.ChoiceReason);
            Assert.Null(view.Codex);
            Assert.Null(view.Akagi);
        }
    }

    [Fact]
    public void HostChecksVerificationAndExpirySeparately()
    {
        var clock = new ManualClock(Now);
        var turn = Turn with { Akagi = Ref, VerificationDeadline = Now + TimeSpan.FromSeconds(1) };
        ComparisonModel? At(DisplayTurn t) => ComparisonModel.FromPublished(
            (Live() with { Turn = t }).At(clock.Now), new());
        var late = turn with { Codex = Cloud with { VerifiedAt = turn.VerificationDeadline!.Value } };
        Assert.Null(At(late)!.Agreement);
        clock.AdvanceTo(turn.VerificationDeadline.Value);
        Assert.Null(At(late)!.Agreement);
        Assert.True(At(turn)!.Detailed);
        clock.AdvanceTo(turn.Deadline);
        Assert.Null(At(turn));
    }

    [Fact]
    public void OtherTurnResponseAndConsumedTiles()
    {
        const string json = """{"id":"a","kind":"pon","tile":"5p","consumed":["0p","5p"],"target":1}""";
        var a = GameAction.FromJson(json);
        foreach (var (change, split) in new[] {
            (json.Replace("0p","5p"), true), (json.Replace(":1",":0"), true),
            (json.Replace("\"0p\",\"5p\"", "\"5p\",\"0p\""), false) })
        {
            var b = GameAction.FromJson(change.Replace("\"a\"", "\"b\""));
            var view = Model(new(Key, Turn.Deadline, new([a, b, Pass], true, []), false,
                Codex: Cloud with { Action = a }, Akagi: Ref with { Action = b }));
            Assert.True(view.Detailed);
            Assert.Equal("合法应答", view.Heading);
            Assert.Equal(split ? "同巡分歧" : "同巡一致", view.Agreement);
            Assert.Equal("碰 五筒 · 上家 · 消耗 赤五筒、五筒", view.Rows[0].Label);
            Assert.Equal("过", view.Rows[2].Label);
        }
    }

    [Fact]
    public void RevocationDoesNotLeaveRows()
    {
        var s = Live() with { Trial = new(Key, Five) };
        foreach (var invalid in new[] { s.Revoke(), new DisplaySnapshot(), s with { Live = false },
            s with { Focused = false }, s with { Connected = false }, s with { TargetConfirmed = false },
            s with { Sync = SyncStatus.Desynchronized }, s with { Session = new(TableSourceKind.SteamVision, 4) },
            s with { Turn = Turn with { IsSelfTurn = false } }, s with { Turn = null },
            s with { Turn = Turn with { Legal = new([Red], false, []) } } })
            Assert.Null(ComparisonModel.FromPublished(invalid, new()));
    }

    [Fact]
    public void MissingAndAmbiguousFactsStayUnknown()
    {
        var view = Model(Turn with { Candidates = [new(Pass, 3), new(Red, 2), new(Red, 1)] });
        Assert.Equal(2, view.Rows.Length);
        Assert.All(view.Rows, r => {
            Assert.Contains("向听 未知", r.Metrics);
            Assert.Equal("进张明细未知", r.Improvements);
            Assert.Equal("打点范围 未知　顺位目标 未知", r.Goal);
        });
        Assert.Null(Model(Turn with { Primary = null, Candidates = null }).Focus);
    }
    [Fact]
    public void StableRefreshKeepsCollapseButNewSignalOpens()
    {
        var first = ComparisonModel.FromPublished(Live("false,true,null,null"), new())!;
        Assert.True(first.ExpandAfter(null, false));
        Assert.False(first.ExpandAfter(first, false));
        var split = ComparisonModel.FromPublished(Live("false,true,null,null") with
            { Turn = Turn with { Akagi = Ref } }, new())!;
        Assert.True(split.ExpandAfter(first, false));
        Assert.False(split.ExpandAfter(split, false));
        Assert.False(Model(Turn).ExpandAfter(split, true));
        Assert.True(split.ExpandAfter(split with { Key = new(Key.Session, "demo/1/1") }, false));
    }

    [Theory]
    [InlineData("discard", true, "摸切")]
    [InlineData("riichi", false, "立直打")]
    public void CompareDiscardParameters(string kind, bool drawn, string label)
    {
        var other = GameAction.FromJson(JsonSerializer.Serialize(new { id = "x", kind, tile = "0m", tsumogiri = drawn }));
        var view = Model(Turn with { Legal = new([Red, other], true, []), Akagi = Ref with { Action = other } });
        Assert.Equal("同巡分歧", view.Agreement);
        Assert.Contains(label, view.Akagi);
    }

    [Fact]
    public void FutureOrMissingCloudDoesNotTrigger()
    {
        foreach (var cloud in new Suggestion?[] { null, Cloud with { VerifiedAt = Now + TimeSpan.FromTicks(1) } })
        {
            var snapshot = Live() with { Turn = Turn with { Akagi = Ref, Codex = cloud } };
            var model = ComparisonModel.FromPublished(snapshot.At(Now), new())!;
            Assert.Null(model.Agreement);
            Assert.False(model.Detailed);
        }
    }
}
