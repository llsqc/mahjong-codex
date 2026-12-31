using System.Collections;
using System.Reflection;
using static Reliability;
using static Verify;

static class StreamChecks
{
    public static void Run(string root, Game[] games)
    {
        var reader = Resolve(root, "WebStream", "FrozenRows").GetMethod("Read")!;
        var cursor = Resolve(root, "App", "Runtime.Composition.MatchCursor");
        var next = cursor.GetMethod("Next")!;
        var clock = Activator.CreateInstance(Resolve(root, "Domain", "MonotonicClock"), TimeProvider.System)!;
        var rowType = Resolve(root, "Domain", "WebRow");
        var list = typeof(List<>).MakeGenericType(rowType);
        int decisions = 0;
        foreach (var g in games)
        {
            var input = (IEnumerable)reader.Invoke(null, [Path.Combine(root, "demo-v1"), g.Id, clock, CancellationToken.None])!;
            var rows = (IList)Activator.CreateInstance(list)!;
            foreach (object row in input) rows.Add(row);
            Need(rows.Count == g.Events, g.Id + " rows");

            using var run = (IDisposable)Activator.CreateInstance(cursor, rows, g.Id, g.Format, clock)!;
            foreach (long seq in g.Sequences)
            {
                object?[] output = [0L];
                Need((bool)next.Invoke(run, output)! && (long)output[0]! == seq, g.Id + " trigger");
                decisions++;
            }
            Need(!(bool)next.Invoke(run, [0L])! &&
                (int)cursor.GetProperty("EventCount")!.GetValue(run)! == g.Events, g.Id + " eof");

            // Perturb authenticated rows after the SHA gate. A rejection by the file reader is insufficient.
            void Reject(string reason, Action<IList> change)
            {
                var bad = (IList)Activator.CreateInstance(list, rows)!;
                change(bad);
                using var attempt = (IDisposable)Activator.CreateInstance(cursor, bad, g.Id, g.Format, clock)!;
                try
                {
                    for (int i = 0; i <= g.Events && (bool)next.Invoke(attempt, [0L])!; i++) { }
                }
                catch (TargetInvocationException e) when (e.InnerException?.GetType().FullName ==
                    "MahjongCodex.Domain.ContractException") { return; }
                throw new InvalidDataException(g.Id + " accepted " + reason);
            }
            int at = g.Events / 2;
            Reject("duplicate", a => a.Insert(at, a[at]));
            Reject("missing", a => a.RemoveAt(at));
            Reject("reorder", a => (a[at], a[at + 1]) = (a[at + 1], a[at]));
            Reject("truncated", a => a.RemoveAt(a.Count - 1));
        }
        Need(decisions == 1498, "decision count");
        Console.WriteLine($"cursor decisions={decisions} duplicate/missing/reordered/truncated rejected={games.Length * 4}");
    }
}
