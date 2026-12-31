using System.Text;
using MahjongCodex.App.Batch23;
using MahjongCodex.App.Demo;
using MahjongCodex.Desktop.History;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Replay;

Console.OutputEncoding = Encoding.UTF8;
string home = AppContext.BaseDirectory;
bool interactive = args.Length == 0;
Console.WriteLine("离线复盘  ·  合成牌谱  ·  仅比较实际动作与模拟建议");
try
{
    var library = (await DemoLibrary.LoadAsync(Path.Combine(home, "demo-v1"), default))
        .ToDictionary(m => m.Id);
    bool Validate(string id, string format, int count, IReadOnlyList<long> seq, IReadOnlyList<int> scores)
        => library.TryGetValue(id, out var match) && match.Format == format && match.EventCount == count &&
           match.FinalScores.SequenceEqual(scores) &&
           match.Hands.SelectMany(h => h.Turns).Select(t => t.Seq).SequenceEqual(seq);

    void Execute(string[] cmd)
    {
        if (cmd is ["list"] or ["list", "east" or "south"])
        {
            string? format = cmd.Length == 1 ? null : cmd[1] == "east" ? "east_only" : "hanchan";
            var items = MatchJournal.History(home, Validate, format);
            Console.WriteLine($"已校验 {items.Count} 场，按存档编号倒序。未通过校验的记录不列出。");
            foreach (var item in items)
            {
                var match = library[item.MatchId];
                Console.WriteLine($"#{item.Slot}  {(item.Format == "hanchan" ? "半庄" : "东风")}  " +
                    $"{match.Title}  ·  {match.Hands.Length} 局  ·  终分 {string.Join(" / ", match.FinalScores)}");
            }
            return;
        }
        if (cmd.Length < 2 || !long.TryParse(cmd[1], out long slot) || slot is < 1 or > 9999999999999999)
            throw new ArgumentException();
        string file = Path.Combine(home, $"match-{slot}.mcj");
        switch (cmd)
        {
            case ["export", _]:
                var data = MatchJournal.Export(home, slot, Validate);
                using (var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    output.Write(data);
                Console.WriteLine($"已导出 {Path.GetFileName(file)}");
                break;
            case ["import", _]:
                if (File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException();
                using (var input = File.OpenRead(file))
                {
                    if (input.Length is <= 0 or > 65536) throw new InvalidDataException();
                    var bytes = new byte[input.Length];
                    input.ReadExactly(bytes);
                    var id = MatchJournal.Import(home, bytes, Validate);
                    Console.WriteLine($"已追加 {library[id].Title}，输入 list 查看新编号。");
                }
                break;
            case ["show" or "diff", _]:
            case ["show", _, _]:
            case ["show", _, _, _]:
                string key = MatchJournal.Open(home, slot, Validate) ?? throw new InvalidDataException();
                Review(library[key], cmd[0] == "diff", Number(cmd, 2), Number(cmd, 3));
                break;
            default: throw new ArgumentException();
        }
    }

    if (!interactive) { Execute(args); return 0; }
    Console.WriteLine("list [east|south]  列出历史，按东风或半庄筛选\nshow 编号 [局号 [巡号]]  逐巡复盘    diff 编号  只看分歧\nexport 编号  导出    import 文件编号  追加导入    q  退出");
    string[] command = ["list"];
    while (true)
    {
        try { Execute(command); }
        catch (Exception e) when (Expected(e)) { Error(e); }
        Console.Write("\n复盘 > ");
        string? line = Console.ReadLine();
        if (line == null || line.Trim() == "q") return 0;
        command = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }
}
catch (Exception e) when (Expected(e))
{
    Error(e);
    if (interactive) Console.ReadLine();
    return 1;
}

static bool Expected(Exception e) => e is IOException or InvalidDataException or UnauthorizedAccessException
    or ArgumentException or System.Text.Json.JsonException;

static void Error(Exception e) => Console.Error.WriteLine(e switch
{
    ArgumentException => "请检查命令、编号或局巡范围，编号从 1 开始。",
    IOException or UnauthorizedAccessException => "读写失败。请检查目录、文件是否存在及权限，导出不会覆盖已有文件。",
    _ => "牌谱、指定记录或交换文件无效，未使用其他对局替代。"
});

static int? Number(string[] args, int i) => args.Length <= i ? null :
    int.TryParse(args[i], out int value) && value > 0 ? value : throw new ArgumentException();

static void Review(DemoMatch match, bool differencesOnly, int? hand, int? turn)
{
    if (hand > match.Hands.Length || (hand is int n && turn > match.Hands[n - 1].Turns.Length))
        throw new ArgumentException();
    Console.WriteLine($"{match.Title}  ·  终分 {string.Join(" / ", match.FinalScores)}");
    int total = 0, different = 0, missing = 0;
    var view = new HistoryViewModel(new());
    for (int i = 0; i < match.Hands.Length; i++)
    {
        if (hand != null && hand != i + 1) continue;
        var h = match.Hands[i];
        var entries = MatchComposition.ReviewHand(h);
        view.Present(new DisplaySnapshot {
            Demo = new(match.Title, h.Label, 1, h.Settlement, null, false, "demo"),
            History = [.. entries]
        });
        var rows = view.Groups.SelectMany(g => g.Rows).ToDictionary(r => r.Key);
        for (int j = 0; j < h.Turns.Length; j++)
        {
            if (turn != null && turn != j + 1) continue;
            var e = entries[j];
            if (!rows.TryGetValue(e.Key, out var row)) throw new InvalidDataException();
            var d = row.Detail;
            bool known = e.Played != null && e.Recommended != null;
            bool diff = known && !DisplayTurn.SameMove(e.Played!, e.Recommended!);
            total++;
            if (!known) missing++;
            if (diff) different++;
            if (differencesOnly && !diff) continue;
            Console.WriteLine($"局 {i+1} · {h.Label} · 巡 {j+1}  |  实际 {d.Played}  |  模拟 {d.Recommendation}  |  {d.Difference}");
            if (turn != null) Console.WriteLine($"依据  {d.Reason}");
        }
    }
    Console.WriteLine($"所选范围共 {total} 巡，动作不同 {different} 巡，证据不足 {missing} 巡。分歧不代表失误。");
}
