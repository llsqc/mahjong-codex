static class Verify
{
    public static void Need(bool ok, string cause)
    {
        if (!ok) throw new InvalidDataException(cause);
    }

    public static void Local(string path)
    {
        path = Path.GetFullPath(path);
        Need(!path.StartsWith(@"\\"), "local paths only");
        for (string? p = path; p != null; p = Path.GetDirectoryName(p))
            Need(!File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint), "link");
    }

    public static void Complete(Game g, Func<(int,int)?> step, Func<bool> saved)
    {
        Need(!saved(), g.Id + " initially saved");
        foreach (var pos in g.Positions)
            Need(step() == pos && !saved(), $"{g.Id} expected {pos}");
        Need(step() == null && saved(), g.Id + " completion");
    }

    static void SelfTest(Game[] games, string demo, string root)
    {
        void Fake(Game g, IEnumerable<(int,int)> positions, bool success = true, bool early = false)
        {
            using var e = positions.GetEnumerator();
            bool done = false;
            (int,int)? Step()
            {
                if (e.MoveNext()) return e.Current;
                done = true;
                return null;
            }
            Complete(g, Step, () => early || (done && success));
        }
        void Reject(string name, Action action)
        {
            try { action(); }
            catch (InvalidDataException) { Console.WriteLine("rejected " + name); return; }
            throw new InvalidDataException("unexpected success " + name);
        }

        foreach (var game in games) Fake(game, game.Positions);
        var g = games[0];
        Reject("short", () => Fake(g, g.Positions.SkipLast(1)));
        Reject("extra", () => Fake(g, g.Positions.Append((0,0))));
        Reject("reorder", () => Fake(g, g.Positions.Reverse()));
        Reject("early save", () => Fake(g, g.Positions, early:true));
        Reject("not saved", () => Fake(g, g.Positions, false));
        void Record(Game record) => Need(g.Matches(record.Id,record.Format,record.Events,
            record.Sequences.ToArray(),record.Scores), "wrong journal");
        Record(g);
        Reject("wrong match", () => Record(g with { Id = games[1].Id }));
        Reject("event count", () => Record(g with { Events = g.Events-1 }));
        Reject("scores", () => Record(g with { Scores = [0,0,0,0] }));
        Reject("journal seq", () => Record(g with { Hands = g.Hands.Reverse().ToArray() }));
        var file = Path.Combine(demo, "demo-01.json");
        File.AppendAllText(file, " ");
        Reject("corrupt", () => Game.Stage(demo, Path.Combine(root,"test")));
        File.Delete(file);
        Reject("missing", () => Game.Stage(demo, Path.Combine(root,"test")));
    }

    static int Main(string[] args)
    {
        try
        {
            Need(args.Length == 2 && args[0] is "selftest" or "candidate",
                "Check selftest <demo-v1> | candidate <package directory>");
            var src = Path.GetFullPath(args[1]);
            Local(src);
            var root = Path.GetFullPath(Path.Combine("scratch", "qa700-" + Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(root);
            Local(root);
            var demo = Path.Combine(root, "demo-v1");
            Console.WriteLine($"mode={args[0]} scratch={Path.GetFileName(root)}");
            var games = Game.Stage(args[0] == "candidate" ? Path.Combine(src, "demo-v1") : src, demo);
            foreach (var g in games)
                Console.WriteLine($"{g.Id} {g.Format} events={g.Events} hands={g.Hands.Length} turns={g.Sequences.Count()} scores={string.Join(',',g.Scores)}");
            Need(games.Sum(g => g.Events) == 13826 && games.Sum(g => g.Hands.Length) == 140 &&
                games.Sum(g => g.Sequences.Count()) == 1498, "baseline totals");
            if (args[0] == "selftest") SelfTest(games, demo, root);
            else new Candidate(src,root,games).Check(games);
            Console.WriteLine($"PASS {args[0]} matches=20 hands=140 events=13826 decisions=1498");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"FAIL {ex.GetBaseException()}");
            return 1;
        }
    }
}
