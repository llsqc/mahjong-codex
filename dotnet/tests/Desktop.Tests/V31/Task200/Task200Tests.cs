using System.Xml.Linq;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Desktop.Theme;
using MahjongCodex.Domain;
using Xunit;
using GameAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.Desktop.Tests.V31.Task200;

public class Task200Tests
{
    static readonly DecisionKey Key = new(new(TableSourceKind.AkagiLog, 1), "demo/1/2");
    static readonly TimeSpan Now = TimeSpan.FromSeconds(2);
    static readonly GameAction Red = GameAction.FromJson("""{"id":"a","kind":"discard","tile":"0m","tsumogiri":false}""");
    static readonly GameAction Five = GameAction.FromJson("""{"id":"b","kind":"discard","tile":"5m","tsumogiri":false}""");
    static readonly Suggestion Cloud = new(Key, Red, AdviceSource.Cloud, Now, "合成理由", ReferenceSource.BotReaction);
    static readonly Suggestion Reference = new(Key, Five, AdviceSource.Akagi, Now, Reference: ReferenceSource.BotReaction);
    static readonly DisplayTurn Turn = new(Key, Now + Now, new([Red, Five], true, []), true, Cloud, Cloud);
    static readonly DisplaySnapshot Live = new()
    {
        Live = true, Connected = true, TargetConfirmed = true, Focused = true, Session = Key.Session,
        Sequence = 2, Sync = SyncStatus.Synchronized, Turn = Turn, Position = Position("null,null,null,null")
    };

    [Fact]
    public void MissingDataAndOptionalPortsStayEmpty()
    {
        var empty = new DisplaySnapshot();
        Assert.Null(empty.Position);
        Assert.Null(empty.History);
        Assert.Null(new ViewSlots().Comparison);
        Assert.Null(new DisplayCommands().ConfirmTarget);
        Assert.Null(new CandidateEvidence(Red).Shanten);
        Assert.Equal(DisplayMode.Hidden, empty.AutomaticMode(Now));
        Assert.Equal(DisplayMode.Compact, Live.AutomaticMode(Now));
        Assert.Equal(DisplayMode.Detailed, (Live with { Preferences = new(Layout: BaseLayout.Detailed) }).AutomaticMode(Now));
        Assert.Equal(Turn.Deadline, Live.At(Now).Turn!.Deadline);
    }

    [Fact]
    public void TrialDoesNotReplacePrimaryOrHistory()
    {
        var key = new HistoryKey(1, "hand1", 1);
        var snapshot = Live with { Trial = new(Key, Five), History = [new(key, Key.Session.Source, Played: Five)] };
        Assert.Same(Red, snapshot.At(Now).Turn!.Primary!.Action);
        Assert.Same(Five, snapshot.At(Now).Trial!.Action);
        Assert.Null(snapshot.Revoke().Trial);
        Assert.Null(snapshot.Revoke().Turn);
        Assert.Same(Five, snapshot.Revoke().History!.Value.Single().Played);
    }

    [Fact]
    public void RejectInactiveStaleAndIncomplete()
    {
        foreach (var s in new[]
        {
            Live with { Live = false }, Live with { Focused = false }, Live with { Connected = false },
            Live with { Position = null },
            Live with { TargetConfirmed = false }, Live with { Sync = SyncStatus.Desynchronized },
            Live with { Session = new(TableSourceKind.SteamVision, 2) },
            Live with { Turn = Turn with { Legal = new([Red], false, []) } },
            Live with { Turn = Turn with { IsSelfTurn = false } }
        })
            Assert.Null(s.At(Now).Turn);
        Assert.Null(Live.At(Turn.Deadline).Turn);
        Assert.Equal(DisplayMode.Status, Live.AutomaticMode(Turn.Deadline));
    }

    [Fact]
    public void ResponsePrecedesOtherTurnCollapse()
    {
        var pass = GameAction.FromJson("""{"id":"p","kind":"pass"}""");
        var response = Live with { Turn = new(Key, Turn.Deadline, new([pass], true, []), false) };
        Assert.Equal(DisplayMode.Detailed, response.AutomaticMode(Now));
        Assert.Equal(DisplayMode.Status, (response with { Turn = null }).AutomaticMode(Now));
    }

    [Theory]
    [InlineData("true,false,null,false", DisplayMode.Compact)]
    [InlineData("false,true,null,false", DisplayMode.Detailed)]
    [InlineData("null,null,true,null", DisplayMode.Detailed)]
    [InlineData("false,false,false,true", DisplayMode.Detailed)]
    public void OnlyOpponentRiichiExpands(string flags, DisplayMode mode)
    {
        Assert.Equal(mode, (Live with { Position = Position(flags) }).AutomaticMode(Now));
    }

    static State Position(string flags) => State.FromJson($$"""
            {"match_format":"east_only","round_wind":"E","round_number":1,"honba":0,"sticks":0,
             "self":0,"dealer":1,"scores":[25000,25000,25000,25000],"riichi":[{{flags}}],
             "hand":["1m","2m","3m","4m","0m","5m","6p","7p","8p","1s","2s","3s","4s","5s"],
             "draw":"5s","discards":[[],[],[],[]],"melds":[[],[],[],[]],"dora_indicators":[]}
            """);

    [Fact]
    public void RejectForeignTrialMissingReferenceAndUnlistedEvidence()
    {
        var pass = GameAction.FromJson("""{"id":"p","kind":"pass"}""");
        var input = Live with
        {
            Trial = new(Key with { DecisionId = "demo/1/1" }, Red),
            Turn = Turn with { Primary = Cloud with { Reference = null }, Candidates = [new(pass), new(Five)] }
        };
        var output = input.At(Now);
        Assert.Null(output.Trial);
        Assert.Null(output.Turn!.Primary);
        Assert.Same(Five, Assert.Single(output.Turn.Candidates!.Value).Action);
    }

    [Fact]
    public void OnlyTimelyLegalSameKeyResultsDisagree()
    {
        var split = Turn with { Akagi = Reference };
        Assert.True(split.HasDisagreement(Now));
        Assert.Equal(DisplayMode.Detailed, (Live with { Turn = split }).AutomaticMode(Now));
        Assert.False((split with { VerificationDeadline = Now }).HasDisagreement(Now));
        Assert.False((split with { Akagi = Reference with { Action = Red } }).HasDisagreement(Now));
        foreach (var bad in new[]
        {
            Reference with { Key = Key with { DecisionId = "demo/1/3" } },
            Reference with { Key = new(new(Key.Session.Source, 2), Key.DecisionId) },
            Reference with { VerifiedAt = Now + Now }, Reference with { Source = AdviceSource.Cloud },
            Reference with { Reference = ReferenceSource.LocalWorker },
            Reference with { Action = GameAction.FromJson("""{"id":"b","kind":"discard","tile":"5m","tsumogiri":true}""") }
        })
        {
            var turn = split with { Akagi = bad };
            Assert.False(turn.HasDisagreement(Now));
            Assert.Null((Live with { Turn = turn }).At(Now).Turn!.Akagi);
        }
    }

    [Fact]
    public void CompareConsumedAsMultisetAndRespectTarget()
    {
        const string json = """{"id":"p","kind":"pon","tile":"5p","consumed":["0p","5p"],"target":3}""";
        var pon = GameAction.FromJson(json);
        var reversed = json.Replace("""["0p","5p"]""", """["5p","0p"]""");
        Assert.True(DisplayTurn.SameMove(pon, GameAction.FromJson(reversed)));
        Assert.False(DisplayTurn.SameMove(pon, GameAction.FromJson(json.Replace("0p", "5p"))));
        Assert.False(DisplayTurn.SameMove(pon, GameAction.FromJson(json.Replace("3", "2"))));
    }

    [Fact]
    public void DictionaryAndAccessibleTileLabels()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Desktop", "Theme")))
            dir = dir.Parent;
        var theme = Path.Combine(dir!.FullName, "src", "Desktop", "Theme");
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var keys = XDocument.Load(Path.Combine(theme, "V31.xaml")).Root!.Elements()
            .ToDictionary(e => e.Attribute(x + "Key")!.Value);
        Assert.Equal("#E7AD39", keys["V31.Gold"].Attribute("Color")!.Value);
        Assert.Equal("#2063A1", keys["V31.Blue"].Attribute("Color")!.Value);
        var labels = (from suit in "mpsz" from n in suit == 'z' ? "1234567" : "0123456789"
                      select TileLabel.Describe(new($"{n}{suit}"))).ToArray();
        Assert.Equal(37, labels.Select(l => l.Name).Distinct().Count());
        Assert.All(labels, l => Assert.True(keys.ContainsKey(l.Ink)));
        Assert.Equal("未知牌", TileLabel.Describe(null).Name);
        Assert.Equal("首选 · 赤五索", TileLabel.Describe(new("0s"), TileMark.Primary).Name);
        Assert.Equal("候选 · 中", TileLabel.Describe(new("7z"), TileMark.Candidate).Name);
    }
}
