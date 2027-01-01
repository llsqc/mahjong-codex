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
    var journal=new MahjongCodex.App.Unified.JournalCommands(home,library);
    void Execute(string[] command) => journal.Execute(Console.Out,command);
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
