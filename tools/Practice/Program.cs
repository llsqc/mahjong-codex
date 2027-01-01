using System.Text;
using MahjongCodex.Practice;
using static MahjongCodex.Practice.PracticeText;
using MahjongCodex.Domain;
using MahjongCodex.Replay;

Console.OutputEncoding = Encoding.UTF8;
string home = AppContext.BaseDirectory;
var menu = new SetupMenu(home);
bool interactive = args.Length == 0 && !Console.IsInputRedirected && !Console.IsOutputRedirected;

void Review(long slot, bool diff)
{
    var game = PracticeJournal.Open(home, slot) ?? throw new InvalidDataException("slot");
    int count = 0, missing = 0, hand = 0, turn = 0;
    Console.WriteLine($"练习记录 #{slot}   {Mode(game.Format)}  ·  {game.Hands} 局");
    foreach (var p in game.Plays)
    {
        if (hand != p.Hand) { hand = p.Hand; turn = 0; }
        turn++;
        bool changed = p.Suggested != null && (p.Played != p.Suggested || p.Drawn != p.SuggestedDrawn);
        if (p.Suggested == null) missing++;
        if (changed) count++;
        if (!diff || changed)
            Console.WriteLine($"第 {hand} 局 · 舍牌 {turn}   实际 {Discard(p.Played,p.Drawn)}   Akagi {Discard(p.Suggested,p.SuggestedDrawn)}{(changed ? "   有分歧" : "")}");
    }
    Console.WriteLine($"本人舍牌 {game.Plays.Length} 次，分歧 {count} 次，无匹配 {missing} 次。分歧不代表失误。");
}

async Task Connect()
{
    Console.WriteLine("仅限四人 AI 练习桌，连接后再开局。输入 1 东风或 2 半庄，其他输入取消。");
    string? format = Console.ReadLine() switch { "1" => "east_only", "2" => "hanchan", _ => null };
    if (format == null) return;
    var (source, path) = menu.Pick();
    if (string.IsNullOrEmpty(path)) return;
    Console.WriteLine($"本场文件  {path}");
    Console.WriteLine($"{Mode(format)} · 只读该文件，终局仅保存本人舍牌与已匹配参考。输入 YES 确认本场授权。");
    if (Console.ReadLine() != "YES") return;
    Console.Clear();
    var clock = new MonotonicClock(TimeProvider.System);
    using var stop = new CancellationTokenSource(TimeSpan.FromHours(2));
    ConsoleCancelEventHandler cancel = (_, e) => { e.Cancel = true; stop.Cancel(); };
    Console.CancelKeyPress += cancel;
    try
    {
        await using var session = source == null ? new Session(path, format, home, clock)
            : new Session(source, format, home, clock);
        string last = "";
        while (!session.Finished)
        {
            if (Console.KeyAvailable && Console.ReadKey(true).Key == ConsoleKey.Q)
            {
                Console.Clear();
                Console.WriteLine("已停止，未完成的对局未存档。");
                return;
            }
            await session.Poll(stop.Token);
            if (session.Finished) break;
            string screen = Screen(session, format);
            if (screen != last)
            {
                Console.Clear();
                Console.WriteLine(screen);
                last = screen;
            }
            await Task.Delay(100, stop.Token);
        }
        Console.Clear();
        if (session.Slot is long slot)
        {
            Console.WriteLine($"已结束连接，接收 {session.Rows} 条记录，其中 {session.Responses} 条响应。已保存 #{slot}。输入 show {slot} 查看全场。");
            Review(slot, true);
        }
        else Console.WriteLine("对局结束，无本人舍牌，未存档。");
    }
    finally { Console.CancelKeyPress -= cancel; }
}

do
{
    try
    {
        if (interactive)
        {
            menu.Status();
            Console.WriteLine("\nAkagi 练习复盘   ·   无联合推理\n1  连接练习桌    2  启动 Akagi    3  路径设置    4  刷新会话\nlist  历史    show 编号  复盘    diff 编号  分歧    q  退出");
            args = (Console.ReadLine() ?? "q").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        }
        switch (args)
        {
            case ["q"]: return 0;
            case ["1"] when interactive: await Connect(); break;
            case ["2"] when interactive: menu.Launch(); break;
            case ["3"] when interactive: menu.Configure(); break;
            case ["4"] when interactive: menu.Refresh(); break;
            case ["list"]:
                var items = PracticeJournal.History(home);
                if (items.Count == 0) Console.WriteLine("暂无有效的练习记录。");
                foreach (var i in items) Console.WriteLine($"#{i.Slot}    {Mode(i.Format)}    {i.Hands} 局    {i.Count} 次本人舍牌");
                break;
            case ["show" or "diff", var number] when long.TryParse(number, out var slot) && slot > 0:
                Review(slot, args[0] == "diff"); break;
            default: throw new ArgumentException();
        }
    }
    catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or FormatException
        or System.ComponentModel.Win32Exception or InvalidOperationException or UnauthorizedAccessException or OperationCanceledException or System.Text.Json.JsonException)
    {
        if (interactive) Console.Clear();
        Console.Error.WriteLine(ex switch {
            OperationCanceledException => "已取消或达到两小时上限。",
            ArgumentException => "请核对命令和本地路径。程序须为 akagi.exe，日志目录须为 logs。",
            InvalidDataException or FormatException => "记录无效、日志变化或事件失同步。请重新选择并从新开局连接。",
            _ => "操作已停止。请检查文件、权限及存档目录，输入 list 确认保存结果。"
        });
        if (!interactive) return 1;
    }
} while (interactive);
return 0;
