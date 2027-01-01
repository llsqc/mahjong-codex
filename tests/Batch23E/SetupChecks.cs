using MahjongCodex.Practice;
using MahjongCodex.Domain;

static class SetupChecks
{
    static void Need(bool ok, string label)
    {
        if (!ok) throw new InvalidDataException(label);
    }

    public static async Task Run(string root, string events)
    {
        var home = Directory.CreateDirectory(Path.Combine(root, "portable")).FullName;
        var workspace = Directory.CreateDirectory(Path.Combine(root, "Akagi")).FullName;
        var local = Directory.CreateDirectory(Path.Combine(home, "Akagi")).FullName;
        string external = Directory.CreateDirectory(Path.Combine(root, "自定义 安装")).FullName;
        string selected = Path.Combine(external, "akagi.exe");
        string beside = Path.Combine(workspace, "akagi.exe");
        File.WriteAllText(Path.Combine(local, "akagi.exe"), "");
        var settings = AkagiSetup.Load(home);
        Need(settings.Resolve(home) == Path.Combine(local, "akagi.exe"), "inside");
        File.WriteAllText(beside, "");
        Need(settings.Resolve(home) == beside && settings.Sessions(home).Count == 0, "sibling");
        string bin = AppContext.BaseDirectory;
        File.Copy(Path.Combine(bin,"CheckPractice.exe"), selected);
        foreach (var file in Directory.GetFiles(bin, "*.dll").Concat(Directory.GetFiles(bin, "CheckPractice.*json")))
            File.Copy(file,Path.Combine(external,Path.GetFileName(file)));
        string logs = Directory.CreateDirectory(Path.Combine(root, "manual", "logs")).FullName;
        new AkagiSetup(external, logs, false).Save(home);
        var custom = AkagiSetup.Load(home);
        Need(custom == new AkagiSetup(selected, logs, false), "persist");
        try { new AkagiSetup(Path.Combine(bin,"CheckPractice.exe")).Save(home); throw new Exception("bad name"); }
        catch (ArgumentException) { }
        Need(AkagiSetup.Load(home) == custom, "prior configuration");
        Need(custom.Launch(home), "offline stub");
        string marker = Path.Combine(external, "stub.started");
        for (int i = 0; i < 100 && !File.Exists(marker); i++) await Task.Delay(50);
        Need(File.Exists(marker) && !custom.Launch(home), "duplicate");
        Need(File.ReadAllText(marker) == external, "working directory");

        string Make(string name, int minutes)
        {
            string folder = Directory.CreateDirectory(Path.Combine(logs, name)).FullName;
            string file = Path.Combine(folder, "inspector.jsonl");
            File.WriteAllText(file, "invalid historical data\n");
            File.SetLastWriteTimeUtc(file, DateTime.UnixEpoch.AddDays(20000).AddMinutes(minutes));
            return file;
        }
        string old = Make("z-last-name", 1), latest = Make("a-first-name", 2);
        Make("browser", 5);
        Make(Path.Combine("nested", "child"), 6);
        var items = custom.Sessions(home);
        Need(items.Count == 2 && items[0].Path == latest && items[1].Path == old, "recent safe metadata");
        File.Move(latest, latest + ".old");
        Make("a-first-name", 2);
        try { await using var ignored = items[0].Open(); throw new Exception("replaced"); }
        catch (IOException) { }
        string tied = Make("another", 2);
        items = custom.Sessions(home);
        Need(items.Count == 3 && items[0].LastWriteUtc == items[1].LastWriteUtc, "tie");
        await using var session = new Session(items.Single(i => i.Path == tied), "east_only", home,
            new MonotonicClock(TimeProvider.System));
        await session.Poll(default);
        Need(session.Rows == 0, "ignore history");
        File.AppendAllText(tied, events);
        await session.Poll(default);
        Need(session.Flow.Active && session.Rows == 3, "append");
        try { await using var ignored = items.Single(i => i.Path == tied).Open(); throw new Exception("reuse"); }
        catch (IOException) { }
        new AkagiSetup().Save(home);
        Need(AkagiSetup.Load(home).Resolve(home) == beside, "reset");
        Console.WriteLine("PASS setup paths, persistence, launch stub, duplicate, discovery, tie, replacement, single-use");
    }
}
