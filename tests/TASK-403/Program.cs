using MahjongCodex.Replay;

if (args.Length != 2 || !Guid.TryParseExact(args[1], "N", out var id))
    throw new ArgumentException("Expected write/read and run identifier.");
var root = Path.GetFullPath($"scratch/practice-{id:N}");
var game = new PracticeGame("hanchan", 8,
    [new(2, 13, "0p", true, "5p", false), new(8, 920, "1z", false, null, null)]);
if (args[0] == "write")
{
    if (Directory.Exists(root) || PracticeJournal.Save(root, game) != 1) throw new Exception("write");
}
else if (args[0] == "read")
{
    var item = PracticeJournal.History(root).Single();
    if (item != new PracticeIndex(1, game.Format, game.Hands, game.Plays.Length)
        || PracticeJournal.Open(root, item.Slot) is not { Format: "hanchan", Hands: 8 } restored
        || !restored.Plays.SequenceEqual(game.Plays)) throw new Exception("read");
}
else throw new ArgumentException("Expected write or read.");
Console.WriteLine($"PASS {args[0]} run={id:N}");
