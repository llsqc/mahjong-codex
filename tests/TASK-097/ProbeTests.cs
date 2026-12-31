using System.Text.Json;
using MahjongCodex.Domain;
using Xunit;

public class ProbeTests
{
    static readonly string Root = Path.GetFullPath("../../../../../", AppContext.BaseDirectory);

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public async Task MatchedTurnAndBothPresenters(string format)
    {
        var fixture = JsonElement.Parse(File.ReadAllBytes(Path.Combine(Root, "migration/fixtures/match.json")));
        var input = fixture.EnumerateArray().Single(c =>
            c.GetProperty("id").GetString() == "match.repeated_" + format).GetProperty("input");
        var rows = input.GetProperty("rows").EnumerateArray().Take(4)
            .Select(r => JsonSerializer.Serialize(r.GetProperty("data")) + "\n");
        var folder = Directory.CreateDirectory(Path.Combine(Root, "scratch/097/logs", Guid.NewGuid().ToString("N")));
        var path = Path.Combine(folder.FullName, "inspector.jsonl");
        try
        {
            var times = new Dictionary<string, double>();
            var (_, turn, advice) = await Probe.Web(path, JsonSerializer.SerializeToElement(new { format, rows }), times);
            Assert.Equal("web-1/1/2", advice.Key.DecisionId);
            Assert.Equal("a2", advice.Action.Id);
            Assert.Equal("a1", advice.Reference!.Value.ActionId);
            Assert.Equal(times["flow"], times["draw"] + times["decision"] + times["mock"] + times["finish"], 8);
            Assert.All(times.Values, t => Assert.True(t >= 0));
            Probe.Display(folder.FullName, TableSourceKind.AkagiLog, turn, advice);
            Probe.Display(folder.FullName, TableSourceKind.SteamVision, turn, advice);
        }
        finally
        {
            File.Delete(path);
            folder.Delete();
        }
    }

    [Fact]
    public async Task FrozenLibrary()
    {
        var times = new Dictionary<string, double>();
        Assert.Equal(1498, await Probe.Demo(times, Path.Combine(Root, "scratch/demo-v1")));
        Assert.True(times["load"] > 0 && times["seek"] > 0);
    }
}
