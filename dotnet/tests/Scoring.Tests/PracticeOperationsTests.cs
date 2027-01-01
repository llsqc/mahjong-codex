using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.Domain;
using Xunit;

namespace MahjongCodex.Scoring.Tests;

public sealed class PracticeOperationsTests
{
    private static readonly Rules Rules = new();
    private static readonly ActionWindow Window = new("discard", 1, new("6m"), []);
    private static Event Drop(string tile) => Event.FromJson(JsonSerializer.Serialize(new
    {
        match_id = "m", hand_id = "h", seq = 0, actor = 1, kind = "discard",
        payload = new { tile, tsumogiri = true }
    }));

    private static State Ready(bool complete = true)
    {
        var node = JsonNode.Parse(ParityTests.Cases["actions.clear"].Input.GetProperty("state").GetRawText())!;
        node["history_complete"] = complete;
        node["discards"] = JsonSerializer.SerializeToNode(new string[][] { [], ["6m"], [], [] });
        return State.FromJson(node.ToJsonString());
    }

    [Fact]
    public void LocalDerivationNeverChangesObservedButtonChecks()
    {
        var s = Ready();
        var discard = Drop("6m");
        var local = Rules.DerivePractice(s, Window, PassedWin.Clear, [discard]);
        Assert.True(local.Result.Legal.Complete);
        Assert.Equal(["ron", "pass"], local.Result.Legal.Actions.Select(a => a.Kind));
        Assert.Contains("buttons", Rules.Enumerate(s, Window, [discard]).Reasons);
        Assert.Contains("buttons", Rules.Inspect(s, Window, PassedWin.Clear, local.Scoring).Legal.Reasons);
        Assert.Empty(Window.Buttons);
        var passed = Rules.DerivePractice(s, Window, PassedWin.Temporary, [discard]);
        Assert.Empty(passed.Result.Legal.Actions);
        Assert.Contains("no_decision", passed.Result.Legal.Reasons);
    }

    [Fact]
    public void MissingOrContradictoryEvidenceIsNotComplete()
    {
        var s = Ready();
        var discard = Drop("6m");
        Assert.False(Rules.DerivePractice(s, Window, PassedWin.Clear, []).Result.Legal.Complete);
        Assert.False(Rules.DerivePractice(s, Window, PassedWin.Clear, [Drop("3m")]).Result.Legal.Complete);
        Assert.False(Rules.DerivePractice(s, Window, PassedWin.Unknown, [discard]).Result.Legal.Complete);
        Assert.False(Rules.DerivePractice(Ready(false), Window, PassedWin.Clear, [discard]).Result.Legal.Complete);
        Assert.False(Rules.DerivePractice(s, Window with { Buttons = default }, PassedWin.Clear, [discard]).Result.Legal.Complete);
        Assert.False(Rules.DerivePractice(s, Window with { Buttons = ["pon"] }, PassedWin.Clear, [discard]).Result.Legal.Complete);
    }
}
