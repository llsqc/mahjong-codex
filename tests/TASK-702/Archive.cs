using System.Collections;
using System.Reflection;
using System.Text.Json.Nodes;
using static Reliability;
using static Verify;
using Validate = System.Func<string,string,int,System.Collections.Generic.IReadOnlyList<long>,System.Collections.Generic.IReadOnlyList<int>,bool>;

sealed class Archive(string root, Game[] games)
{
    readonly Type journal = Resolve(root, "Replay", "MatchJournal");
    static readonly Validate Deny = (_, _, _, _, _) => false;
    bool Valid(string id, string format, int count, IReadOnlyList<long> seq, IReadOnlyList<int> scores) =>
        games.Any(g => g.Matches(id, format, count, seq, scores));

    MethodInfo Api(string name, params Type[] types) =>
        journal.GetMethod(name, BindingFlags.Public | BindingFlags.Static, types)
        ?? throw new MissingMethodException("required MatchJournal." + name);

    public void Seed()
    {
        var save = Api("Save", typeof(string), typeof(string), typeof(string), typeof(int),
            typeof(IReadOnlyList<long>), typeof(IReadOnlyList<int>));
        foreach (var g in games)
            save.Invoke(null, [root, g.Id, g.Format, g.Events, g.Sequences.ToArray(), g.Scores]);
    }

    static void Rejected(string label, Func<object?> invoke)
    {
        try { Need(invoke() == null, "accepted " + label); }
        catch (TargetInvocationException e) when (e.InnerException is InvalidDataException or
            ArgumentException or FormatException or IOException or System.Text.Json.JsonException) { return; }
    }

    public void Check(bool extended)
    {
        var load = Api("Load", typeof(string), typeof(Validate));
        string Slot(int n) => Path.Combine(Folder(root), $"{n:D16}.json");
        string original = Snapshot(root);
        Need(Directory.GetFiles(Folder(root)).Length == games.Length, "unexpected slot count");
        foreach (int n in Enumerable.Range(1, games.Length)) Local(Slot(n));
        string? Last() => (string?)load.Invoke(null, [root, (Validate)Valid]);
        Need(Last() == games[^1].Id, "latest record");
        string tail = Slot(games.Length);
        var bytes = File.ReadAllBytes(tail);
        try
        {
            File.WriteAllBytes(tail, bytes[..^1]);
            Rejected("truncated latest or fallback", () => Last());
            var entry = JsonNode.Parse(bytes)!;
            entry["Sequences"]![0] = games[^1].Sequences.First() + 1;
            File.WriteAllText(tail, entry.ToJsonString());
            Rejected("mismatched latest or fallback", () => Last());
        }
        finally { File.WriteAllBytes(tail, bytes); }
        Need(Last() == games[^1].Id && original == Snapshot(root), "restored latest");
        Console.WriteLine("latest truncated/mismatched rejected without fallback");
        if (!extended)
        {
            Console.WriteLine("BASELINE ONLY History/Open/Export/Import NOT TESTED");
            return;
        }

        var history = Api("History", typeof(string), typeof(Validate), typeof(string));
        var open = Api("Open", typeof(string), typeof(long), typeof(Validate));
        var export = Api("Export", typeof(string), typeof(long), typeof(Validate));
        var import = Api("Import", typeof(string), typeof(byte[]), typeof(Validate));
        var itemType = Resolve(root, "Replay", "JournalItem");
        Need(history.ReturnType == typeof(IReadOnlyList<>).MakeGenericType(itemType) &&
            open.ReturnType == typeof(string) && export.ReturnType == typeof(byte[]) &&
            import.ReturnType == typeof(string), "archive signature");
        void History(string? format = null, int skip = 0, bool denied = false)
        {
            var items = (IEnumerable)history.Invoke(null, [root, denied ? Deny : (Validate)Valid, format])!;
            var actual = items.Cast<dynamic>().Select(i => ((long)i.Slot, (string)i.MatchId, (string)i.Format));
            var expected = games.Select((g, i) => ((long)i + 1, g.Id, g.Format))
                .Where(i => !denied && i.Item1 != skip && (format == null || i.Format == format)).Reverse();
            Need(actual.SequenceEqual(expected), "history order/filter/validation");
        }
        string? Open(string dir, long n, Validate validate) => (string?)open.Invoke(null, [dir, n, validate]);
        byte[]? Export(long n, Validate validate) => (byte[]?)export.Invoke(null, [root, n, validate]);
        History();
        History("east_only");
        History("hanchan");
        History(denied: true);
        foreach (var (index, game) in games.Index())
        {
            Need(Open(root, index + 1, Valid) == game.Id, "open selected slot");
        }
        Rejected("unknown slot", () => Open(root, 999, Valid));
        Rejected("denied open", () => Open(root, 1, Deny));
        Rejected("denied export", () => Export(1, Deny));
        foreach (int n in new[] { 6, games.Length })
        {
            string file = Slot(n);
            var saved = File.ReadAllBytes(file);
            try
            {
                File.WriteAllBytes(file, saved[..^1]);
                History(skip: n);
                Rejected("corrupt open", () => Open(root, n, Valid));
                Rejected("corrupt export", () => Export(n, Valid));
                Need(Open(root, 1, Valid) == games[0].Id, "neighbour isolated");
            }
            finally { File.WriteAllBytes(file, saved); }
        }

        string dest = Directory.CreateDirectory(Path.Combine(root, "portable")).FullName;
        string? Import(byte[] data, Validate validate) => (string?)import.Invoke(null, [dest, data, validate]);
        byte[] first = Export(1, Valid)!;
        byte[] second = Export(6, Valid)!;
        Need(first.Length > 0 && second.Length > 0 && Import(first, Valid) == games[0].Id &&
            Open(dest, 1, Valid) == games[0].Id, "first transfer");
        void Denied(string reason, byte[] data, Validate validate)
        {
            string before = Snapshot(dest);
            Rejected(reason, () => Import(data, validate));
            Need(Snapshot(dest) == before, "failed import changed destination");
        }
        Denied("denied import", second, Deny);
        Denied("truncated", second[..^1], Valid);
        var changed = second.ToArray();
        changed[changed.Length / 2] ^= 1;
        Denied("modified", changed, Valid);
        Denied("oversize", new byte[4 << 20], Valid);
        Need(Import(second, Valid) == games[5].Id && Open(dest, 2, Valid) == games[5].Id &&
            Open(dest, 1, Valid) == games[0].Id &&
            (string?)load.Invoke(null, [dest, (Validate)Valid]) == games[5].Id, "append transfer");
        Need(Snapshot(root) == original, "source changed");
        Console.WriteLine("archive history=20 filters=2 corrupt=2 roundtrip=2 import_rejections=4");
    }
}
