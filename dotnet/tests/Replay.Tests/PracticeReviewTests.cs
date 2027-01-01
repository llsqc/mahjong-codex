using System.Security.Cryptography;
using System.Text;
using MahjongCodex.Domain;
using Xunit;

namespace MahjongCodex.Replay.Tests;

public sealed class PracticeReviewTests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory,
        "../../../../../../scratch", $"task405-{Guid.NewGuid():N}"));
    public void Dispose() => root.Delete(true);
    private string PathFor(long slot) => Path.Combine(root.FullName, "practice-journal-v1", $"{slot:D16}.mcj");
    private static PracticeGame Game(string? reason) => new("east_only", 1, [new(1, 3, "2z", false, null, null)])
    {
        Details = [new PracticeDetail("normal", null, false, null, 100, ["2z","0s"], "2z", [])
            { MissReason = reason }],
        Rounds = [new("E", 1, 0, [25000,25000,25000,25000], null, "unknown")]
    };

    [Fact]
    public void LegacyMissingFieldAndKnownReasonsRoundTrip()
    {
        foreach (var reason in new string?[] { null, "no_match", "repeated_early", "no_window" })
        {
            var slot = PracticeJournal.Save(root.FullName, Game(reason));
            var body = Encoding.UTF8.GetString(File.ReadAllBytes(PathFor(slot))[..^32]);
            if (reason == null) Assert.DoesNotContain("MissReason", body);
            else Assert.Contains($"\"MissReason\":\"{reason}\"", body);
            Assert.Equal(reason, PracticeJournal.Open(root.FullName, slot)!.Details![0].MissReason);
        }
        Assert.Equal(4, PracticeJournal.History(root.FullName).Count);
    }

    [Fact]
    public void RejectsInvalidAndMatchedReasonsBeforeSaving()
    {
        foreach (var invalid in new[] { "", "NO_MATCH", "other", "no_match ", "repeated_early\0" })
            Assert.Throws<InvalidDataException>(() => PracticeJournal.Save(root.FullName, Game(invalid)));
        foreach (bool expired in new[] { true, false })
        {
            var game = Game("no_window");
            var detail = game.Details![0] with { MatchMs = 10, ThinkMs = expired ? 5000 : 15, Expired = expired };
            var matched = game with
            {
                Plays = [game.Plays[0] with { Suggested = "0s", SuggestedDrawn = true }],
                Details = [detail]
            };
            Assert.Throws<InvalidDataException>(() => PracticeJournal.Save(root.FullName, matched));
        }
        Assert.Empty(root.GetFileSystemInfos());
    }

    [Fact]
    public void RechecksummedUnknownReasonIsIsolated()
    {
        PracticeJournal.Save(root.FullName, Game(null));
        var slot = PracticeJournal.Save(root.FullName, Game("no_match"));
        string json = Encoding.UTF8.GetString(File.ReadAllBytes(PathFor(slot))[..^32]);
        var body = Encoding.UTF8.GetBytes(json.Replace("no_match", "bad"));
        File.WriteAllBytes(PathFor(slot), [.. body, .. SHA256.HashData(body)]);
        Assert.Null(PracticeJournal.Open(root.FullName, slot));
        Assert.Equal(1, Assert.Single(PracticeJournal.History(root.FullName)).Slot);
    }

    [Fact]
    public void FourteenFacesFitConsoleAndRedFivesRemainDistinct()
    {
        string[] hand = ["0m","5m","0p","5p","0s","5s","1z","2z","3z","4z","5z","6z","7z","9s"];
        string[] rows = PracticeTiles.Render(hand, "0m", "5m").Split(Environment.NewLine);
        Assert.All(rows, row =>
        {
            Assert.InRange(row.Length, 1, 79);
            Assert.All(row, c => Assert.InRange(c, ' ', '~'));
        });
        Assert.All(rows[..^1], row => Assert.Equal(70, row.Length));
        Assert.StartsWith("| 5*|| 5 || 5*|| 5 || 5*|| 5 |", rows[1]);
        Assert.Contains("| E || S || W || N ||WHT||GRN||RED|", rows[1]);
        Assert.StartsWith("|MAN||MAN||PIN||PIN||SOU||SOU||WND|", rows[2]);
        Assert.StartsWith("| P || S |", rows[4]);
    }

    [Fact]
    public void MarksOneCopyAndCombinesIdenticalChoices()
    {
        string[] hand = ["2z","2z","5m","5m"];
        string Marks(string? a, string? b) => PracticeTiles.Render(hand, a, b).Split(Environment.NewLine)[4];
        Assert.Equal("| B ||   ||   ||   |", Marks("2z", "2z"));
        Assert.Equal("| S ||   || P ||   |", Marks("5m", "2z"));
        Assert.Equal("|   ||   || P ||   |", Marks("5m", null));
        Assert.Equal("|   ||   ||   ||   |", Marks(null, null));
        Assert.Equal("|   ||   ||   ||   |", Marks("1p","1s"));
        Assert.Contains("P absent", PracticeTiles.Render(hand, "1p", null));
        Assert.Contains("unavailable", PracticeTiles.Render([], "2z", null));
    }

    [Fact]
    public void RejectsInvalidTileAndControlText()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PracticeTiles.Render(new string[15], null, null));
        Assert.Throws<ContractException>(() => PracticeTiles.Render(["0z"], null, null));
        Assert.Throws<ContractException>(() => PracticeTiles.Render(["1m"], "1m\n", null));
        Assert.Throws<ContractException>(() => PracticeTiles.Render([], null, "\u001b"));
    }

    [Fact]
    public void ChineseFacesStayAlignedInDoubleWidthColumns()
    {
        string[] hand = ["0m","5m","0p","5p","0s","5s","1z","2z","3z","4z","5z","6z","7z","2z"];
        string[] rows = PracticeTiles.RenderChinese(hand, "0m", "5m").Split(Environment.NewLine);
        Assert.Equal(7, rows.Length);
        Assert.All(rows[..^1], row => Assert.Equal(71, row.Sum(c => c < 128 ? 1 : 2)));
        Assert.Equal("|赤五| 五 |赤五| 五 |赤五| 五 | 东 | 南 | 西 | 北 | 白 | 发 | 中 | 南 |", rows[1]);
        Assert.StartsWith("| 万 | 万 | 筒 | 筒 | 索 | 索 | 字 |", rows[2]);
        Assert.StartsWith("| 实 | 荐 |", rows[4]);
        Assert.All(rows[4].Split('|')[3..^1], cell => Assert.Equal("    ", cell));
    }

    [Fact]
    public void ChineseSharesValidationAndMarksOnlyTheFirstCopy()
    {
        string[] hand = ["2z","2z","2m"];
        string Marks(string? a, string? b) => PracticeTiles.RenderChinese(hand, a, b).Split(Environment.NewLine)[4];
        Assert.Equal("| 同 |    |    |", Marks("2z", "2z"));
        Assert.Equal("| 荐 |    | 实 |", Marks("2m", "2z"));
        Assert.Equal("| 实 |    |    |", Marks("2z", null));
        Assert.Equal("|    |    |    |", Marks(null, null));
        Assert.Contains("建议牌未找到", PracticeTiles.RenderChinese(hand, "2z", "1z"));
        Assert.Contains("手牌缺失", PracticeTiles.RenderChinese([], null, null));
        Assert.Throws<ContractException>(() => PracticeTiles.RenderChinese(["1m"], null, "0z"));
    }
}
