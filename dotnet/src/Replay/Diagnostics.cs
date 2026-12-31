using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using MahjongCodex.Domain;

namespace MahjongCodex.Replay;

public enum Outcome { Delivered, Missed, NoAnswer, Timeout, Cancelled, Invalid, Stale, Error }
public enum Segment { State, Decision, Validation, Total }

// Indexes are zero-based positions in the original ordered legal list. No wire IDs or text.
public sealed record Review(int Number, TableSourceKind Source, string Format, Outcome Outcome,
    AdviceSource? Origin, ReferenceSource? ReferenceOrigin, int? Reference, int? Delivered, int? Played,
    bool Fallback, bool CloudTimeout, ImmutableSortedDictionary<Segment, double> Milliseconds)
{
    public bool? Changed => Played.HasValue && Delivered.HasValue ? Played != Delivered : null;
    public bool? Agrees => Origin == AdviceSource.Cloud && Reference.HasValue && Delivered.HasValue
        ? Reference == Delivered : null;
}

public sealed record Latency(int Count, double? MedianMs, double? P95Ms)
{
    internal static Latency From(IEnumerable<double> samples)
    {
        var values = samples.Order().ToArray();
        int n = values.Length;
        return n == 0 ? new(0, null, null) : new(n,
            (values[(n - 1) / 2] + values[n / 2]) / 2, values[(int)((95L * n - 1) / 100)]);
    }
}

public sealed record Rate(int Count, int Denominator)
{
    public double? Fraction => Denominator == 0 ? null : (double)Count / Denominator;
}

public sealed class Statistics
{
    public int Opportunities { get; }
    public int Failed => Opportunities - Counts[Outcome.Delivered];
    public ImmutableSortedDictionary<Outcome, int> Counts { get; }
    public ImmutableSortedDictionary<Segment, Latency> Timing { get; }
    public Rate Success { get; }
    public Rate Changed { get; }
    public Rate Agreement { get; }
    public Rate Fallback { get; }
    public Rate CloudTimeout { get; }
    public Rate MissingReference { get; }

    internal Statistics(IEnumerable<Review> reviews)
    {
        var rows = reviews.ToArray();
        Opportunities = rows.Length;
        Counts = Enum.GetValues<Outcome>().ToImmutableSortedDictionary(k => k, k => rows.Count(r => r.Outcome == k));
        Timing = Enum.GetValues<Segment>().ToImmutableSortedDictionary(k => k,
            k => Latency.From(rows.Where(r => r.Milliseconds.ContainsKey(k)).Select(r => r.Milliseconds[k])));
        Success = new(Counts[Outcome.Delivered], Opportunities);
        Changed = new(rows.Count(r => r.Changed == true), rows.Count(r => r.Changed.HasValue));
        Agreement = new(rows.Count(r => r.Agrees == true), rows.Count(r => r.Agrees.HasValue));
        Fallback = new(rows.Count(r => r.Fallback), Opportunities);
        CloudTimeout = new(rows.Count(r => r.CloudTimeout), Opportunities);
        MissingReference = new(rows.Count(r => !r.Reference.HasValue), Opportunities);
    }
}

public sealed record Group(TableSourceKind Source, string Format, Statistics Statistics);
public sealed record ReplayReport(int Version, int SourceFailures, int Duplicates,
    ImmutableArray<Review> Turns, Statistics Overall, ImmutableArray<Group> Groups);

// Single writer, one build and one evidence stream. Snapshot copies stay sealed.
public sealed class Diagnostics(int version)
{
    private readonly List<Review> rows = [];
    private readonly HashSet<(TableSession, string)> keys = [];
    internal int SourceFailures { get; set; }
    internal int Duplicates { get; private set; }

    internal bool Begin(DecisionKey key)
    {
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key.DecisionId)));
        if (keys.Add((key.Session, digest))) return true;
        Duplicates++;
        return false;
    }

    public void Missed(DecisionKey key, string format)
    {
        if (format is not ("east_only" or "hanchan" or "unknown")) throw new ArgumentException("format");
        if (Begin(key)) Add(new(0, key.Session.Source, format, Outcome.Missed,
            null, null, null, null, null, false, false, ImmutableSortedDictionary<Segment, double>.Empty));
    }

    internal int Add(Review row)
    {
        rows.Add(row with { Number = rows.Count + 1 });
        return rows.Count - 1;
    }

    internal void Played(int index, int action) => rows[index] = rows[index] with { Played = action };

    public ReplayReport Report() => new(version, SourceFailures, Duplicates, [.. rows], new(rows),
        [.. rows.GroupBy(r => (r.Source, r.Format)).Select(g => new Group(g.Key.Source, g.Key.Format, new(g)))]);
}
