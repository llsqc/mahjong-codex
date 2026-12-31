using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using static Verify;

static class Reliability
{
    static int Main(string[] args)
    {
        try
        {
            if (args is ["interrupt" or "reopen", var id] && Guid.TryParseExact(id, "N", out _))
            {
                string copy = Root(id);
                Local(copy);
                Restart(copy, args[0] == "interrupt");
                return 0;
            }
            Need(args is ["baseline" or "candidate" or "archive", _], "Check702 baseline|candidate|archive <trusted directory>");
            string source = Path.GetFullPath(args[1]);
            Local(source);
            string token = Guid.NewGuid().ToString("N");
            string root = Root(token);
            Directory.CreateDirectory(root);
            Local(root);
            Console.WriteLine($"writer pid={Environment.ProcessId} copy=qa702-{token}");
            var games = Game.Stage(Path.Combine(source, "demo-v1"), Path.Combine(root, "demo-v1"));
            if (args[0] == "archive")
            {
                string replay = Path.Combine(source, "MahjongCodex.Replay.dll");
                Local(replay);
                File.Copy(replay, Path.Combine(root, Path.GetFileName(replay)));
                var archive = new Archive(root, games);
                archive.Seed();
                archive.Check(true);
                Console.WriteLine("PASS archive only");
                return 0;
            }
            new Candidate(source, root, games).Check(games);
            Console.WriteLine("saved games=20 decisions=" + games.Sum(g => g.Sequences.Count()));
            string before = Snapshot(root);
            Child("interrupt", token, 72);
            Need(Snapshot(root) == before, "interruption changed records");
            Child("reopen", token, 0);
            Need(Snapshot(root) == before, "reopen changed records");
            StreamChecks.Run(root, games);
            new Archive(root, games).Check(args[0] == "candidate");
            Console.WriteLine($"PASS {args[0]} games=20");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL " + ex.GetBaseException().Message);
            return 1;
        }
    }

    static string Root(string id) => Path.GetFullPath(Path.Combine("scratch", "qa702-" + id));
    public static string Folder(string root) => Path.Combine(root, "match-journal-v1");

    public static string Snapshot(string root)
    {
        string folder = Folder(root);
        if (!Directory.Exists(folder)) return "";
        Local(folder);
        return string.Join("|", Directory.GetFileSystemEntries(folder).Order(StringComparer.Ordinal).Select(file =>
        {
            Local(file);
            return Path.GetFileName(file) + ":" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
        }));
    }

    static void Child(string phase, string token, int expected)
    {
        var host = Environment.ProcessPath!;
        var start = new ProcessStartInfo(host)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        if (Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
        start.ArgumentList.Add(phase);
        start.ArgumentList.Add(token);
        using var child = Process.Start(start) ?? throw new IOException("child startup");
        var stdout = child.StandardOutput.ReadToEndAsync();
        var stderr = child.StandardError.ReadToEndAsync();
        if (!child.WaitForExit(120000))
        {
            child.Kill();
            child.WaitForExit();
            throw new TimeoutException(phase);
        }
        Console.Write(stdout.GetAwaiter().GetResult());
        Console.Error.Write(stderr.GetAwaiter().GetResult());
        Need(child.ExitCode == expected, phase + " exit " + child.ExitCode);
        Console.WriteLine($"{phase} pid={child.Id} exit={expected}");
    }

    public static Type Resolve(string root, string module, string type)
    {
        string path = Path.Combine(root, $"MahjongCodex.{module}.dll");
        Local(path);
        return Assembly.LoadFrom(path).GetType($"MahjongCodex.{module}.{type}", true)!;
    }

    static void Restart(string root, bool interrupt)
    {
        // No inherited in-memory state: check the pinned bytes and reload the library from disk.
        string demo = Path.Combine(root, "demo-v1");
        var games = Game.Stage(demo, Path.Combine(root, "verified-" + Guid.NewGuid().ToString("N")));
        var loader = Resolve(root, "App", "Demo.DemoLibrary").GetMethod("LoadAsync")!;
        var task = (Task)loader.Invoke(null, [demo, CancellationToken.None])!;
        task.GetAwaiter().GetResult();
        var library = task.GetType().GetProperty("Result")!.GetValue(task)!;
        Resolve(root, "App", "Batch23.MatchComposition").GetMethod("Configure")!.Invoke(null, [root]);
        var bridge = Resolve(root, "App", "Batch23.MatchBridge");
        Delegate Binding(string name) => (Delegate)bridge.GetProperty(name)!.GetValue(null)!;
        string? last = (string?)Binding("LastCompleted").DynamicInvoke(library);
        Need(last == games[^1].Id, "latest not recovered");
        var game = interrupt ? games[0] : games[^1];
        var match = ((IEnumerable)library).Cast<object>().Single(m => (string)((dynamic)m).Id == game.Id);
        var run = (IDisposable)Binding("Start").DynamicInvoke(match)!;
        var type = Resolve(root, "App", "Batch23.IMatchRun");
        var next = type.GetMethod("Next")!;
        var saved = type.GetProperty("Saved")!;
        int turns = 0;
        using (run)
        {
            foreach (var (hand, turn) in game.Positions)
            {
                object?[] pos = [0, 0];
                Need((bool)next.Invoke(run, pos)! && (int)pos[0]! == hand && (int)pos[1]! == turn &&
                    !(bool)saved.GetValue(run)! && ((dynamic)match).Hands[hand].Turns[turn].Seq == game.Hands[hand][turn],
                    "restart decision");
                if (++turns == 5 && interrupt) Environment.Exit(72); // bypass Dispose before completion
            }
            // Stop at the final decision rather than committing another completed match.
        }
        Need(!interrupt && (string?)Binding("LastCompleted").DynamicInvoke(library) == last, "restart state");
        Console.WriteLine($"cold replay {last} turns={turns} no extra commit");
    }
}
