using System.Text;
using MahjongCodex.Practice;
using static MahjongCodex.Practice.PracticeText;
using MahjongCodex.Domain;
using MahjongCodex.Replay;

Console.OutputEncoding = Encoding.UTF8;
string home = AppContext.BaseDirectory;
var menu = new SetupMenu(home);
bool interactive = args.Length == 0 && !Console.IsInputRedirected && !Console.IsOutputRedirected;

if (interactive && !PracticeWindow.Open(home)) return 0;

void Review(long slot, bool diff, bool issues = false)
{
    var game = PracticeJournal.Open(home, slot) ?? throw new InvalidDataException("slot");
    PracticeReview.Write(slot, game, diff, Console.Out, issues);
}

async Task Connect()
{
    Console.WriteLine("仅限四人 AI 练习桌，连接后再开局。输入 1 东风或 2 半庄，其他输入取消。");
    string? format = Console.ReadLine() switch { "1" => "east_only", "2" => "hanchan", _ => null };
    if (format == null) return;
    var (source, path) = menu.Pick();
    if (string.IsNullOrEmpty(path)) return;
    Console.WriteLine($"本场文件  {path}");
    Console.WriteLine($"{Mode(format)} · 只读该文件，终局本地保存本人手牌与舍牌、宝牌指示、参考时延及四家点数。输入 YES 确认本场授权。");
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
        while (!session.Finished)
        {
            if (Console.KeyAvailable && Console.ReadKey(true).Key == ConsoleKey.Q)
            {
                Console.Clear();
                Console.WriteLine("已停止。可用 pending 核对未完成检查点。");
                return;
            }
            await session.Poll(stop.Token);
            if (session.Finished) break;
            if (session.NextScreen() is string screen)
            {
                Console.Clear();
                Console.WriteLine(screen);
                session.MarkDisplayed();
            }
            await Task.Delay(session.PollDelayMs, stop.Token);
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
            Console.WriteLine("\nAkagi 练习复盘   ·   无联合推理\n0  图形界面    1  连接练习桌    2  启动 Akagi    3  路径设置    4  刷新会话    5  离线重建\npending [编号]  未完成记录    rebuilt [编号]  离线重建记录\nlist  历史    show 编号  复盘    diff 编号  分歧    issues 编号  提示异常    q  退出");
            args = (Console.ReadLine() ?? "q").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        }
        switch (args)
        {
            case ["q"]: return 0;
            case ["0"] when interactive: if (!PracticeWindow.Open(home)) return 0; break;
            case ["1"] when interactive: await Connect(); break;
            case ["2"] when interactive: menu.Launch(); break;
            case ["3"] when interactive: menu.Configure(); break;
            case ["4"] when interactive: menu.Refresh(); break;
            case ["5"] when interactive: ArchiveMenu.Import(home,menu); break;
            case ["pending"]: ArchiveMenu.ListPending(home); break;
            case ["pending", var key] when Guid.TryParseExact(key,"N",out var id):
                ArchiveMenu.Review(PracticeJournal.OpenCheckpoint(home,id),0); break;
            case ["rebuilt"]:
                foreach (var entry in PracticeJournal.History(Path.Combine(home,"practice-rebuilt")))
                    Console.WriteLine($"离线重建 #{entry.Slot}  {Mode(entry.Format)}  {entry.Hands} 局  {entry.Count} 次舍牌");
                break;
            case ["rebuilt",var index] when long.TryParse(index,out var rebuilt):
                ArchiveMenu.Review(PracticeJournal.Open(Path.Combine(home,"practice-rebuilt"),rebuilt),rebuilt); break;
            case ["list"]:
                var items = PracticeJournal.History(home);
                if (items.Count == 0) Console.WriteLine("暂无有效的练习记录。");
                foreach (var i in items) Console.WriteLine($"#{i.Slot}    {Mode(i.Format)}    {i.Hands} 局    {i.Count} 次本人舍牌");
                break;
            case ["show" or "diff" or "issues", var number] when long.TryParse(number, out var slot) && slot > 0:
                Review(slot, args[0] == "diff", args[0] == "issues"); break;
            default: throw new ArgumentException();
        }
    }
    catch (Exception ex) when (ex is IOException or OverflowException or InvalidDataException or ArgumentException or FormatException
        or System.ComponentModel.Win32Exception or InvalidOperationException or KeyNotFoundException or UnauthorizedAccessException or OperationCanceledException or System.Text.Json.JsonException)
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
