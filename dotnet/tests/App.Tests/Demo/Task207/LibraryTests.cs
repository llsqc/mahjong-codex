using System.Text.Json;
using System.Text.Json.Nodes;
using MahjongCodex.App.Demo;
using Xunit;

namespace MahjongCodex.App.Tests.Demo.Task207;

public class LibraryTests
{
    private static readonly string Scratch = Path.GetFullPath(
        "../../../../../../scratch", AppContext.BaseDirectory);
    private static readonly string Library = Path.Combine(Scratch, "demo-v1");

    [Fact]
    public async Task ReplaysFrozenLibraryWithExactHandBoundariesAndSidecars()
    {
        var matches = await DemoLibrary.LoadAsync(Library, CancellationToken.None);
        Assert.Equal(20, matches.Length);
        Assert.Equal(10, matches.Count(m => m.Format == "east_only"));
        Assert.Equal(10, matches.Count(m => m.Format == "hanchan"));
        Assert.Equal(13826, matches.Sum(m => m.EventCount));
        var hands = matches.SelectMany(m => m.Hands).ToArray();
        Assert.Equal(140, hands.Length);
        Assert.Equal(1826, hands.Sum(h => h.Notes.Length));
        Assert.Equal(1498, hands.Sum(h => h.Turns.Length));
        Assert.Equal(20, matches.Select(m => m.Hands[0].Turns[0].Entry.Key.Generation).Distinct().Count());

        Assert.Contains(hands.SelectMany(h => h.Turns), t => t.Entry.Played?.Kind == "discard");

        for (int i = 0; i < matches.Length; i++)
        {
            var match = matches[i];
            Assert.Equal($"demo-{i + 1:00}", match.Id);
            using var doc = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(Library, match.Id + ".json")));
            var root = doc.RootElement;
            var events = root.GetProperty("events");
            Assert.Equal(events.GetArrayLength(), match.EventCount);
            Assert.Equal(Points(root, "final_scores"), match.FinalScores.ToArray());
            var notes = JsonSerializer.Deserialize<DemoNote[]>(root.GetProperty("annotations"),
                new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            var starts = Enumerable.Range(0, match.EventCount)
                .Where(n => events[n].GetProperty("type").GetString() == "start_kyoku").ToArray();
            Assert.Equal(starts.Length, match.Hands.Length);
            for (int j = 0; j < starts.Length; j++)
            {
                var hand = match.Hands[j];
                int next = j + 1 < starts.Length ? starts[j + 1] : match.EventCount - 1;
                var after = next == match.EventCount - 1 ? match.FinalScores.ToArray() : Points(events[next], "scores");
                Assert.Equal(after, hand.ScoresAfter.ToArray());
                Assert.Contains("自摸", hand.Settlement);
                Assert.Equal(notes.Where(n => n.Seq > starts[j] && n.Seq <= next), hand.Notes);
                Assert.NotEmpty(hand.Turns);
                var concealed = events[starts[j]].GetProperty("tehais")[0].EnumerateArray()
                    .Select(t => Normalize(t.GetString()!)).ToList();
                int cursor = starts[j] + 1;
                long previous = starts[j];
                foreach (var turn in hand.Turns)
                {
                    Assert.InRange(turn.Seq, previous + 1, (long)next);
                    previous = turn.Seq;
                    Assert.Equal(notes.Where(n => n.Seq == turn.Seq), turn.Notes);
                    Assert.Null(turn.Entry.Recommended);
                    Assert.Null(turn.Entry.Origin);
                    var state = turn.Entry.Position!;
                    Assert.Equal(0, state.Self);
                    Assert.InRange(state.EffectiveCount, 13, 14);
                    Assert.DoesNotContain(null, state.Hand);
                    Assert.Equal(4, state.Scores.Length);
                    while (cursor < turn.Seq)
                    {
                        var action = events[cursor++];
                        if (!action.TryGetProperty("actor", out var actor) || actor.GetInt32() != 0) continue;
                        switch (action.GetProperty("type").GetString())
                        {
                            case "tsumo": concealed.Add(TileCode(action)); break;
                            case "dahai": Assert.True(concealed.Remove(TileCode(action))); break;
                            case "chi" or "pon":
                                foreach (var tile in action.GetProperty("consumed").EnumerateArray())
                                    Assert.True(concealed.Remove(Normalize(tile.GetString()!)));
                                break;
                        }
                    }
                    Assert.Equal(concealed.Order(), state.Hand.Select(t => t!.Code).Order());
                    var trigger = events[(int)turn.Seq - 1];
                    if (trigger.GetProperty("type").GetString() == "tsumo")
                        Assert.Equal(TileCode(trigger), state.Draw?.Code);
                    if (turn.Entry.Played is { Kind: "discard" } played)
                    {
                        var actual = events[(int)turn.Seq];
                        Assert.Equal("dahai", actual.GetProperty("type").GetString());
                        Assert.Equal(0, actual.GetProperty("actor").GetInt32());
                        Assert.Equal(TileCode(actual), played.Move.Tile?.Code);
                    }
                }
            }
        }
    }

    private static string TileCode(JsonElement e) => Normalize(e.GetProperty("pai").GetString()!);

    private static string Normalize(string code)
    {
        return code.Length switch
        {
            1 => $"{1 + "ESWNPFC".IndexOf(code[0])}z",
            3 => $"0{code[1]}",
            _ => code
        };
    }

    private static int[] Points(JsonElement e, string key) =>
        e.GetProperty(key).EnumerateArray().Select(v => v.GetInt32()).ToArray();

    [Fact]
    public async Task HonorsPreCancellation()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            DemoLibrary.LoadAsync(Library, new CancellationToken(true)));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("extra")]
    [InlineData("swapped")]
    [InlineData("schema")]
    [InlineData("order")]
    [InlineData("whitespace")]
    public async Task RejectsNonCanonicalInput(string scenario)
    {
        var copy = Directory.CreateDirectory(Path.Combine(Scratch, Guid.NewGuid().ToString("N")));
        try
        {
            string FileAt(int n) => Path.Combine(copy.FullName, $"demo-{n:00}.json");
            for (int i = 1; i <= 20; i++)
                File.Copy(Path.Combine(Library, $"demo-{i:00}.json"), FileAt(i));
            switch (scenario)
            {
                case "missing": File.Delete(FileAt(20)); break;
                case "extra": File.WriteAllText(FileAt(21), "{}"); break;
                case "swapped":
                    File.Move(FileAt(1), FileAt(0));
                    File.Move(FileAt(2), FileAt(1));
                    File.Move(FileAt(0), FileAt(2));
                    break;
                case "schema" or "order":
                    var record = JsonNode.Parse(File.ReadAllBytes(FileAt(1)))!;
                    if (scenario == "schema") record["schema_version"] = 2;
                    else
                    {
                        var events = record["events"]!.AsArray();
                        var start = events[1];
                        events.RemoveAt(1);
                        events.Insert(2, start);
                    }
                    File.WriteAllText(FileAt(1), record.ToJsonString());
                    break;
                case "whitespace": File.AppendAllText(FileAt(1), " "); break;
            }
            await Assert.ThrowsAsync<InvalidDataException>(() => DemoLibrary.LoadAsync(copy.FullName, default));
        }
        finally
        {
            copy.Delete(true);
        }
    }
}
