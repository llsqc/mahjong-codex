using MahjongCodex.Replay;
using static MahjongCodex.Practice.PracticeText;

namespace MahjongCodex.Practice;

internal static class ArchiveMenu
{
    public static void Import(string home, SetupMenu menu)
    {
        Console.WriteLine("仅离线重建本人四人 AI 练习。1 东风  2 半庄  其他取消");
        string? format = Console.ReadLine() switch { "1" => "east_only", "2" => "hanchan", _ => null };
        if (format == null) return;
        var (_, path) = menu.Pick();
        if (string.IsNullOrWhiteSpace(path)) return;
        Console.WriteLine("输入文件内场次，从 1 开始，仅在 end_game 后换场。");
        if (!int.TryParse(Console.ReadLine(), out int n) || n < 1) return;
        Console.WriteLine($"{path}\n{Mode(format)} 第 {n} 场。离线读取至本场结束，同源检查点核对通过后自动合档并清理该检查点，否则无检查点时单独存为重建档。输入 YES 确认。");
        if (Console.ReadLine() != "YES") return;
        var (slot,recovered) = Session.Archive(home,path,format,n,default);
        Console.WriteLine(recovered ? $"已恢复完整记录 #{slot}，使用 show {slot} 查看。" :
            $"离线重建 #{slot}，使用 rebuilt {slot} 查看。");
    }

    public static void ListPending(string home)
    {
        var ids = PracticeJournal.Checkpoints(home);
        if (ids.Count == 0) Console.WriteLine("暂无未完成记录。");
        foreach (var id in ids)
            if (PracticeJournal.OpenCheckpoint(home, id) is { } game)
                Console.WriteLine($"{id:N}  {Mode(game.Format)}  至第 {game.Hands} 局  {game.Plays.Length} 次舍牌  恢复 {game.Recoveries} 次");
    }

    public static void Review(PracticeGame? game, long slot)
    {
        if (game == null) throw new InvalidDataException("slot");
        Console.WriteLine(slot > 0 ? "离线重建 · 计时取自日志，不含实机首显" : "未完成检查点 · 不作为终局");
        PracticeReview.Write(slot, game, false, Console.Out);
        foreach (var op in game.Operations ?? [])
            Console.WriteLine($"第{op.Hand}局 #{op.Seq}  {op.Scope}  建议 {op.Suggested ?? "—"}  实际 {op.Actual ?? op.Outcome}  匹配 {op.MatchMs?.ToString() ?? "—"} ms  首显 {op.DisplayMs?.ToString() ?? "—"} ms");
    }
}
