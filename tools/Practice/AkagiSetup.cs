using System.Diagnostics;
using System.Text.Json;
using MahjongCodex.WebStream.Discovery;

namespace MahjongCodex.Practice;

public sealed record AkagiSetup(string? Exe = null, string? Logs = null, bool Discover = true)
{
    private const string FileName = "akagi.local.json";
    private static readonly JsonSerializerOptions Options = new()
    {
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true
    };

    static string Local(string path)
    {
        path = path.Trim().Trim('"').Replace('/', '\\');
        if (!Path.IsPathFullyQualified(path) || !char.IsAsciiLetter(path[0]) || path[1] != ':' ||
            path[3..].Contains(':') || path.Any(char.IsControl))
            throw new ArgumentException("local_path");
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (new DriveInfo(full[..3]).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram))
            throw new ArgumentException("drive");
        for (string? part = full; part != null; part = Path.GetDirectoryName(part))
            if ((File.Exists(part) || Directory.Exists(part)) && File.GetAttributes(part).HasFlag(FileAttributes.ReparsePoint))
                throw new ArgumentException("link");
        return full;
    }

    public static string ProgramPath(string path)
    {
        var full = Local(path);
        if (Directory.Exists(full)) full = Local(Path.Combine(full, "akagi.exe"));
        if (!Path.GetFileName(full).Equals("akagi.exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
            throw new ArgumentException("akagi.exe");
        return full;
    }

    public static string LogPath(string path)
    {
        string full = Local(path);
        if (!Path.GetFileName(full).Equals("logs", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("logs");
        return full;
    }

    public string Resolve(string home)
    {
        if (Exe != null) return ProgramPath(Exe);
        string sibling = Path.GetFullPath(Path.Combine(home, "..", "Akagi", "akagi.exe"));
        return ProgramPath(File.Exists(sibling) ? sibling : Path.Combine(home, "Akagi", "akagi.exe"));
    }

    public string LogRoot(string home) => LogPath(Logs ??
        Path.Combine(Path.GetDirectoryName(Resolve(home))!, "logs"));

    public IReadOnlyList<PracticeSource> Sessions(string home)
    {
        string root = LogRoot(home);
        return Directory.Exists(root) ? PracticeSource.Discover(root, default) : [];
    }

    public static AkagiSetup Load(string home)
    {
        string file = Path.Combine(home, FileName);
        if (!File.Exists(file)) return new();
        using var input = File.OpenRead(Local(file));
        if (input.Length > 32768) throw new InvalidDataException("settings");
        return JsonSerializer.Deserialize<AkagiSetup>(input, Options) ?? throw new InvalidDataException("settings");
    }

    public void Save(string home)
    {
        var clean = this with { Exe = Exe == null ? null : ProgramPath(Exe), Logs = Logs == null ? null : LogPath(Logs) };
        string file = Local(Path.Combine(home, FileName));
        string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            JsonSerializer.Serialize(output, clean, Options);
        File.Move(temp, file, true);
    }

    public static bool Running(string exe)
    {
        bool found = false;
        foreach (var process in Process.GetProcessesByName("akagi"))
        {
            using (process)
            {
                try { found |= string.Equals(process.MainModule?.FileName, exe, StringComparison.OrdinalIgnoreCase); }
                catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            }
        }
        return found;
    }

    public bool Launch(string home)
    {
        string path = Resolve(home);
        if (Running(path)) return false;
        using var started = Process.Start(new ProcessStartInfo(path)
        {
            WorkingDirectory = Path.GetDirectoryName(path)!,
            UseShellExecute = false
        }) ?? throw new IOException("start");
        return true;
    }
}
