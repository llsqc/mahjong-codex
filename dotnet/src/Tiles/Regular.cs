namespace MahjongCodex.Tiles;

// Each suit supplies minimum missing tile counts indexed by 2 * melds + pair.
internal sealed class Regular
{
    private const int Impossible = 15;
    private const int Capacity = 8192;
    private readonly Dictionary<long, int[]> cache = new();
    private readonly Queue<long> insertionOrder = new();

    public int Calculate(int[] hand, int[] reserved, int needed)
    {
        Span<int> costs = stackalloc int[10];
        Span<int> next = stackalloc int[10];
        costs.Fill(Impossible);
        costs[0] = 0;
        for (int start = 0; start < 34; start += 9)
        {
            var options = Suit(hand.AsSpan(start, Math.Min(9, 34 - start)), reserved.AsSpan(start));
            next.Fill(Impossible);
            for (int i = 0; i <= 2 * needed + 1; i++)
            {
                if (costs[i] == Impossible) continue;
                for (int j = 0; i + j <= 2 * needed + 1; j++)
                {
                    if ((i & j & 1) != 0) continue; // Only one pair across all suits.
                    next[i + j] = Math.Min(next[i + j], costs[i] + options[j]);
                }
            }
            next.CopyTo(costs);
        }
        return costs[2 * needed + 1] - 1;
    }

    private int[] Suit(ReadOnlySpan<int> hand, ReadOnlySpan<int> reserved)
    {
        // Leading 1 distinguishes seven honors from nine numbered ranks.
        long key = 1;
        for (int i = 0; i < hand.Length; i++)
            key = key * 25 + hand[i] * 5 + reserved[i];

        lock (cache)
            if (cache.TryGetValue(key, out var hit)) return hit;

        var costs = Build(hand, reserved);
        lock (cache)
        {
            if (cache.TryGetValue(key, out var hit)) return hit;
            if (cache.Count == Capacity) cache.Remove(insertionOrder.Dequeue());
            insertionOrder.Enqueue(key);
            cache.Add(key, costs);
        }
        return costs;
    }

    // Here and Ahead are obligations from runs started at earlier ranks.
    private readonly record struct Target(int Melds, int Pair, int Here, int Ahead);

    private static int[] Build(ReadOnlySpan<int> hand, ReadOnlySpan<int> reserved)
    {
        var current = new Dictionary<Target, int> { [default] = 0 };
        var next = new Dictionary<Target, int>();
        for (int rank = 0; rank < hand.Length; rank++)
        {
            next.Clear();
            foreach (var (target, cost) in current)
            {
                var (melds, pair, here, ahead) = target;
                int space = 4 - reserved[rank] - here;
                for (int eye = 0; eye <= 1 - pair; eye++)
                for (int triplet = 0; triplet <= 1 && melds + triplet <= 4; triplet++)
                {
                    int used = 2 * eye + 3 * triplet;
                    if (used > space) continue;
                    int limit = hand.Length == 9 && rank < 7
                        ? Math.Min(4 - melds - triplet, space - used) : 0;
                    for (int runs = 0; runs <= limit; runs++)
                    {
                        var key = new Target(melds + triplet + runs, pair + eye, ahead + runs, runs);
                        int missing = cost + Math.Max(0, here + used + runs - hand[rank]);
                        if (missing < next.GetValueOrDefault(key, Impossible)) next[key] = missing;
                    }
                }
            }
            (current, next) = (next, current);
        }
        var result = new int[10];
        Array.Fill(result, Impossible);
        foreach (var (target, cost) in current)
            result[2 * target.Melds + target.Pair] = cost;
        return result;
    }
}
