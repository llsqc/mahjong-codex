using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using static Verify;

sealed class Candidate
{
    readonly object library;
    readonly object[] matches;
    readonly Type bridge, run;
    readonly MethodInfo configure, load;
    readonly string root;

    public Candidate(string source, string root, Game[] games)
    {
        this.root = root;
        foreach (var f in Directory.EnumerateFiles(source, "MahjongCodex.*.dll"))
        {
            Local(f);
            var target = Path.Combine(root, Path.GetFileName(f));
            File.Copy(f, target);
            Console.WriteLine($"{Path.GetFileName(f)} SHA256={Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(target)))}");
        }
        var app = Assembly.LoadFrom(Path.Combine(root, "MahjongCodex.App.dll"));
        var demo = app.GetType("MahjongCodex.App.Demo.DemoLibrary", true)!;
        var task = (Task)demo.GetMethod("LoadAsync")!.Invoke(null, [Path.Combine(root, "demo-v1"), CancellationToken.None])!;
        task.GetAwaiter().GetResult();
        library = task.GetType().GetProperty("Result")!.GetValue(task)!;
        matches = ((IEnumerable)library).Cast<object>().ToArray();
        Need(matches.Length == games.Length, "library count");
        for (int i = 0; i < matches.Length; i++)
        {
            var g = games[i];
            dynamic m = matches[i];
            Need(g.Matches(m.Id, m.Format, m.EventCount, g.Sequences.ToArray(), m.FinalScores), g.Id + " metadata");
            Need(m.Hands.Length == g.Hands.Length, g.Id + " hand count");
            for (int h = 0; h < g.Hands.Length; h++)
            {
                dynamic turns = m.Hands[h].Turns;
                Need(turns.Length == g.Hands[h].Length, g.Id + " turn count");
                for (int t = 0; t < g.Hands[h].Length; t++)
                    Need(turns[t].Seq == g.Hands[h][t], $"{g.Id} sequence {h}/{t}");
            }
        }
        Console.WriteLine("DemoLibrary projection OK");
        const string prefix = "MahjongCodex.App.Batch23.";
        bridge = app.GetType(prefix + "MatchBridge", true)!;
        run = app.GetType(prefix + "IMatchRun", true)!;
        configure = app.GetType(prefix + "MatchComposition", true)!.GetMethod("Configure", [typeof(string)])!;
        load = Assembly.LoadFrom(Path.Combine(root, "MahjongCodex.Replay.dll"))
            .GetType("MahjongCodex.Replay.MatchJournal", true)!.GetMethod("Load")!;
        Configure();
    }

    void Configure() => configure.Invoke(null, [root]);
    Delegate Get(string name) => (Delegate)(bridge.GetProperty(name)!.GetValue(null)
        ?? throw new InvalidDataException("unbound " + name));
    string? Last() => (string?)Get("LastCompleted").DynamicInvoke(library);
    IDisposable Start(int i) => (IDisposable)Get("Start").DynamicInvoke(matches[i])!;
    bool Saved(IDisposable r) => (bool)run.GetProperty("Saved")!.GetValue(r)!;
    (int,int)? Step(IDisposable r)
    {
        object?[] args = [0,0];
        return (bool)run.GetMethod("Next")!.Invoke(r,args)! ? ((int)args[0]!, (int)args[1]!) : null;
    }

    // The journal has its own subdirectory, but the contract does not fix its layout.
    HashSet<(string Path, string Hash)> JournalState()
    {
        var files = new HashSet<(string Path, string Hash)>();
        void Visit(string dir)
        {
            Local(dir);
            foreach (string path in Directory.EnumerateFileSystemEntries(dir))
            {
                Local(path);
                if (Directory.Exists(path)) Visit(path);
                else files.Add((Path.GetRelativePath(root, path),
                    Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))));
            }
        }
        foreach (var dir in Directory.EnumerateDirectories(root))
            if (Path.GetFileName(dir) != "demo-v1") Visit(dir);
        return files;
    }

    void CheckRecord(Game game, string phase)
    {
        bool observed = false;
        Func<string,string,int,IReadOnlyList<long>,IReadOnlyList<int>,bool> validate =
            (id, format, n, seq, scores) =>
            {
                bool match = game.Matches(id, format, n, seq, scores);
                observed |= match;
                return match;
            };
        Need((string?)load.Invoke(null, [root,validate]) == game.Id && observed, game.Id + " " + phase);
    }

    public void Check(Game[] games)
    {
        Need(Last() is null, "dirty start");
        var state = JournalState();
        using (var r = Start(0))
            Need(Step(r) == (0,0) && !Saved(r), "early save");
        Need(Last() is null && JournalState().SetEquals(state), "saved on dispose");
        for (int i = 0; i < games.Length; i++)
        {
            var g = games[i];
            using (var r = Start(i))
                Complete(g, () => Step(r), () => Saved(r));
            var current = JournalState();
            Need(state.IsProperSubsetOf(current), g.Id + " journal did not append or history changed");
            state = current;
            CheckRecord(g, "journal");
            Configure();
            Need(Last() == g.Id, g.Id + " reopen");
            Console.WriteLine($"{g.Id} saved + reopened");
        }
        // Load intentionally checks only the latest record. All earlier snapshots must survive.
        Need(state.SetEquals(JournalState()), "history changed after reopen");
        Console.WriteLine($"history verified={games.Length}");
        // Damage only the private staging copy, after the library has been read.
        var file = Path.Combine(root, "demo-v1", "demo-01.json");
        var original = File.ReadAllBytes(file);
        File.AppendAllText(file, " ");
        RejectStart("corrupt");
        File.Delete(file);
        RejectStart("missing");
        File.WriteAllBytes(file, original);
        Need(Last() == games[^1].Id && JournalState().SetEquals(state), "journal changed after faults");
        using var reopened = Start(games.Length - 1);
        Need(Step(reopened) == (0,0) && !Saved(reopened), "cannot resume from first decision");
    }

    void RejectStart(string name)
    {
        try
        {
            using var r = Start(0);
            _ = Step(r);
            throw new InvalidDataException(name + " match accepted");
        }
        catch (TargetInvocationException ex) when (ex.InnerException is IOException or InvalidDataException
            or InvalidOperationException or ArgumentException || ex.InnerException?.GetType().Name == "ContractException")
        {
            Console.WriteLine($"{name} rejected via {ex.InnerException.GetType().Name}");
        }
    }
}
