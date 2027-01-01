using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;

namespace MahjongCodex.Replay.Tests;

public sealed class PracticeJournalV2Tests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory,
        "../../../../../../scratch", $"task404-{Guid.NewGuid():N}"));
    public void Dispose() => root.Delete(true);
    private string PathFor(long slot) => Path.Combine(root.FullName, "practice-journal-v1", $"{slot:D16}.mcj");
    private long Save(PracticeGame game) => PracticeJournal.Save(root.FullName, game);
    private PracticeGame? Open(long slot) => PracticeJournal.Open(root.FullName, slot);
    private void Reject(PracticeGame g) => Assert.Throws<InvalidDataException>(() => Save(g));
    private static PracticeGame Legacy => new("east_only", 1, [new(1, 1, "0m", true, "1z", false)]);
    private static PracticeDetail Detail => new("normal", 20, false, 30, 40, ["0m","1z"], "0m", ["0p"]);
    private static PracticeRound Round => new("E", 1, 0, [25000,25000,25000,25000], null, "unknown");
    private static PracticeGame V2 => Legacy with { Details = [Detail], Rounds = [Round], Self = 3, Recoveries = 2 };

    [Fact]
    public void MixedVersionsKeepLegacyBytesAndRestoreExpiredMatches()
    {
        Assert.Equal(1, Save(Legacy));
        byte[] old = File.ReadAllBytes(PathFor(1));
        Assert.Equal("""{"Version":1,"Slot":1,"Game":{"Format":"east_only","Hands":1,"Plays":[{"Hand":1,"Seq":1,"Played":"0m","Drawn":true,"Suggested":"1z","SuggestedDrawn":false}]}}""",
            Encoding.UTF8.GetString(old[..^32]));
        var g = V2 with
        {
            Format = "hanchan", Hands = 3,
            Plays = [Legacy.Plays[0], new(1, 2, "0s", true, "0s", true), new(3, 99, "7z", false, null, null)],
            Details = [Detail with { Kind = "riichi", MatchMs = 4999, DisplayMs = 4999, ThinkMs = 5000, Expired = true },
                new("locked", 0, false, null, 0, ["0s","1m"], "0s", []),
                new("normal", null, false, null, 7200000, [], null, [])],
            Rounds = [Round, Round with { Wind = "S", Result = "win", EndScores = [32000,23000,22000,23000] },
                Round with { Wind = "N", Number = 4, Result = "deal_in", Honba = 7 }]
        };
        string expected = JsonSerializer.Serialize(g);
        Assert.Equal(2, Save(g));
        g.Details![0].Tiles[0] = "bad";
        g.Rounds![0].Scores[0] = 0;
        Assert.Equal(expected, JsonSerializer.Serialize(Open(2)));
        Assert.Equal(3, Save(Legacy));
        Assert.Equal(new long[] {3,2,1}, PracticeJournal.History(root.FullName).Select(x=>x.Slot));
        Assert.Null(Open(1)!.Details);
        Assert.Null(Open(3)!.Rounds);
        Assert.Equal(old, File.ReadAllBytes(PathFor(1)));
    }

    [Fact]
    public void RejectsMismatchedEvidenceAndInvalidRounds()
    {
        foreach (var g in new[] { V2 with { Self = -1 }, V2 with { Self = 4 }, V2 with { Recoveries = -1 },
            V2 with { Details = null }, V2 with { Rounds = null }, V2 with { Details = [] }, V2 with { Rounds = [] },
            V2 with { Details = [null!] }, V2 with { Rounds = [null!] }, Legacy with { Recoveries = 1 } }) Reject(g);
        foreach (var r in new[] { Round with { Wind = "X" }, Round with { Number = 0 }, Round with { Number = 5 },
            Round with { Honba = -1 }, Round with { Scores = [] }, Round with { EndScores = [1,2,3] },
            Round with { Result = "private" } }) Reject(V2 with { Rounds = [r] });
        Assert.Empty(root.GetFileSystemInfos());
    }

    [Fact]
    public void RejectsBadTimingsTilesAndUnmatchedReferences()
    {
        foreach (var d in new[] { Detail with { Kind = "other" }, Detail with { ThinkMs = -1 },
            Detail with { ThinkMs = 7200001 }, Detail with { MatchMs = -1 }, Detail with { MatchMs = null },
            Detail with { MatchMs = 5000, ThinkMs = 5001, DisplayMs = null, Expired = true },
            Detail with { DisplayMs = 5000, ThinkMs = 5000, Expired = true }, Detail with { DisplayMs = 19 },
            Detail with { DisplayMs = 41 }, Detail with { MatchMs = 41, DisplayMs = null },
            Detail with { Expired = true }, Detail with { ThinkMs = 5000 },
            Detail with { Tiles = ["0m"] }, Detail with { Tiles = new string[15] }, Detail with { Tiles = null! },
            Detail with { Tiles = ["0m",null!] }, Detail with { Draw = "m0" }, Detail with { Draw = "5m" },
            Detail with { Dora = new string[6] }, Detail with { Dora = ["0z"] } }) Reject(V2 with { Details = [d] });
        var unmatched = V2 with { Plays = [Legacy.Plays[0] with { Suggested = null, SuggestedDrawn = null }] };
        Reject(unmatched);
        Reject(unmatched with { Details = [Detail with { MatchMs = null }] });
        Reject(unmatched with { Details = [Detail with { MatchMs = null, DisplayMs = null, Expired = true, ThinkMs = 5000 }] });
        Assert.Empty(root.GetFileSystemInfos());
    }

    [Fact]
    public void RejectsRechecksummedInvalidFieldsAndIsolatesBadSlot()
    {
        Save(Legacy);
        Save(V2);
        Save(V2);
        byte[] bytes = File.ReadAllBytes(PathFor(2));
        string json = Encoding.UTF8.GetString(bytes[..^32]);
        foreach (var bad in new[] { json.Replace("\"Version\":2", "\"Version\":1"),
            json.Replace("\"Self\":3,", ""), json.Replace("\"DisplayMs\":30,", ""),
            json.Replace("\"Self\":3", "\"Self\":3,\"Self\":1"), json.Replace("\"Kind\":", "\"extra\":1,\"Kind\":"),
            json.Replace("\"ThinkMs\":40", "\"ThinkMs\":10"), json.Replace("\"E\"", "\"X\""),
            json.Replace("\"0p\"", "\"0z\"") })
        {
            Assert.NotEqual(json, bad);
            var body = Encoding.UTF8.GetBytes(bad);
            File.WriteAllBytes(PathFor(2), [.. body, .. SHA256.HashData(body)]);
            Assert.Null(Open(2));
            Assert.Equal(new long[] {3,1}, PracticeJournal.History(root.FullName).Select(x=>x.Slot));
        }
        Assert.Equal(4, Save(V2));
    }

    [Fact]
    public void FullSizeRoundTrip()
    {
        var game = V2 with
        {
            Hands = 256,
            Plays = Enumerable.Range(1,4096).Select(n=>Legacy.Plays[0] with { Hand = (n-1)/16+1, Seq = n }).ToArray(),
            Details = Enumerable.Repeat(Detail with { Tiles = ["0m","1m","2m","3m","4m","5m","6m","7m","8m","9m","1z","2z","3z","4z"],
                Dora = ["1p","2p","3p","4p","5p"], ThinkMs = 7200000, Expired = true },4096).ToArray(),
            Rounds = Enumerable.Repeat(Round with { Wind = "W", Result = "draw" },256).ToArray()
        };
        Assert.Equal(4096, Open(Save(game))!.Details!.Length);
        Assert.True(new FileInfo(PathFor(1)).Length > 1024 * 1024);
    }
}
