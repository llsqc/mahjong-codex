using MahjongCodex.WebStream.Discovery;
using Microsoft.Win32;

namespace MahjongCodex.Practice;

internal sealed class SetupMenu(string home)
{
    AkagiSetup? current;

    public void Status()
    {
        current = null;
        try
        {
            current = AkagiSetup.Load(home);
            var path = current.Resolve(home);
            Console.WriteLine($"\nAkagi  ·  {(AkagiSetup.Running(path) ? "运行中" : "未启动")}  ·  {(current.Exe == null ? "自动" : "自定义")}\n{path}");
            Console.WriteLine($"日志  {current.LogRoot(home)}    自动发现{(current.Discover ? "开" : "关")}");
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException
            or InvalidDataException or System.Text.Json.JsonException)
        {
            Console.WriteLine("Akagi 路径或配置不可用。输入 3 重新设置，仍可手动指定日志或查看复盘。");
        }
    }

    static string? Browse()
    {
        string? choice = null;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var dialog = new OpenFileDialog { Title = "选择 Akagi", Filter = "Akagi|akagi.exe", CheckFileExists = true };
                if (dialog.ShowDialog() == true) choice = dialog.FileName;
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null) throw new IOException("dialog", failure);
        return choice;
    }

    public void Configure()
    {
        Console.WriteLine("输入安装目录或 akagi.exe 完整路径，B 浏览，A 恢复自动查找，回车取消。");
        string? choice = Console.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(choice)) return;
        if (choice.Equals("b", StringComparison.OrdinalIgnoreCase)) choice = Browse();
        if (choice == null) return;
        var exe = choice.Equals("a", StringComparison.OrdinalIgnoreCase) ? null : AkagiSetup.ProgramPath(choice);
        Console.WriteLine("自定义 logs 目录可粘贴完整路径，回车使用程序旁的 logs。");
        string? raw = Console.ReadLine()?.Trim();
        if (raw == null) return;
        var logs = raw == "" ? null : AkagiSetup.LogPath(raw);
        Console.WriteLine("连接时自动发现最新会话？回车启用，N 只手动输入。");
        var setting = new AkagiSetup(exe, logs, !string.Equals(Console.ReadLine()?.Trim(), "n", StringComparison.OrdinalIgnoreCase));
        setting.Save(home);
        current = setting;
        Console.WriteLine("路径已保存在本机便携目录。");
    }

    public void Launch()
    {
        if (current == null) throw new ArgumentException();
        Console.WriteLine(current.Launch(home) ? "已发送启动请求。准备好练习桌后按 1 连接，先不要开局。" : "选定的 Akagi 已在运行，无需重复启动。");
    }

    IReadOnlyList<PracticeSource> Candidates()
    {
        try
        {
            var items = current?.Sessions(home) ?? [];
            if (items.Count == 0) Console.WriteLine("尚无会话，请检查程序和 logs 目录，或稍后刷新。");
            for (int i = 0; i < Math.Min(10, items.Count); i++)
            {
                var item = items[i];
                var name = Path.GetFileName(Path.GetDirectoryName(item.Path));
                Console.WriteLine($"{i+1,2}   {item.LastWriteUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}    {item.Size} 字节    {name}");
            }
            return items;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Console.WriteLine("无法发现会话，请核对路径设置或手动指定文件。");
            return [];
        }
    }

    public void Refresh() => Candidates();

    public (PracticeSource? Source, string? Path) Pick()
    {
        if (current?.Discover == true)
        {
            while (true)
            {
                Console.WriteLine("最近 10 个会话，按最后写入时间倒序。请核对是否为本次练习。");
                var items = Candidates();
                bool latest = items.Count == 1 || items.Count > 1 && items[0].LastWriteUtc > items[1].LastWriteUtc;
                Console.WriteLine((latest ? "回车选最新，" : "") + "输入编号选择，R 刷新，M 手动指定，Q 取消。");
                var input = Console.ReadLine()?.Trim().ToUpperInvariant();
                if (input is null or "Q") return default;
                if (input == "M") break;
                if (input == "R") continue;
                if (latest && input == "") input = "1";
                if (int.TryParse(input, out int n) && n >= 1 && n <= Math.Min(items.Count, 10))
                    return (items[n-1], items[n-1].Path);
            }
        }
        Console.WriteLine("粘贴本次 inspector.jsonl 的完整路径，回车取消。");
        return (null, Console.ReadLine()?.Trim().Trim('"'));
    }
}
