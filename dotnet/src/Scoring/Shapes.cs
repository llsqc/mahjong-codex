using MahjongCodex.Domain;

namespace MahjongCodex.Scoring;

internal sealed record Group(int Start, bool Run = false, bool Open = false, bool Kan = false);
internal sealed record Shape(string Kind, int Eye, Group[] Groups, bool Narrow);

internal static class Shapes
{
    internal static int Index(Tile t) => "mpsz".IndexOf(t.Base[1]) * 9 + t.Base[0] - '1';
    internal static bool Outside(int i) => i >= 27 || i % 9 is 0 or 8;
    internal static IEnumerable<Tile> Physical(Move m) => m.Tile == null ? m.Consumed : m.Consumed.Append(m.Tile);
    internal static Group Fixed(Move m) => new(Physical(m).Min(Index), m.Kind == "chi",
        m.Kind != "ankan", m.Kind is "ankan" or "kakan" or "daiminkan");

    private static IEnumerable<Group[]> Partitions(int[] counts)
    {
        int i = Array.FindIndex(counts, n => n > 0);
        if (i < 0)
        {
            yield return [];
            yield break;
        }
        if (counts[i] >= 3)
        {
            counts[i] -= 3;
            foreach (var rest in Partitions(counts)) yield return [new(i), .. rest];
            counts[i] += 3;
        }
        if (i < 27 && i % 9 < 7 && counts[i + 1] > 0 && counts[i + 2] > 0)
        {
            for (int j = i; j <= i + 2; j++) counts[j]--;
            foreach (var rest in Partitions(counts)) yield return [new(i, Run: true), .. rest];
            for (int j = i; j <= i + 2; j++) counts[j]++;
        }
    }

    internal static IEnumerable<Shape> All(IEnumerable<Tile> hand, Group[] melds, int win, bool tsumo)
    {
        int[] counts = new int[34];
        foreach (var t in hand) counts[Index(t)]++;
        if (Enumerable.Range(0, 34).All(i => Outside(i) == (counts[i] > 0)))
            yield return new("kokushi", -1, [], counts[win] == 2);
        if (counts.Count(n => n == 2) == 7) yield return new("pairs", -1, [], true);
        for (int eye = 0; eye < 34; eye++)
        {
            if (counts[eye] < 2) continue;
            counts[eye] -= 2;
            foreach (var groups in Partitions(counts))
            {
                if (eye == win) yield return new("regular", eye, [.. melds, .. groups], true);
                for (int j = 0; j < groups.Length; j++)
                {
                    var g = groups[j];
                    int pos = win - g.Start;
                    if (g.Run && pos is >= 0 and <= 2)
                    {
                        bool narrow = pos == 1 || (g.Start % 9, pos) is (0, 2) or (6, 0);
                        yield return new("regular", eye, [.. melds, .. groups], narrow);
                    }
                    else if (!g.Run && pos == 0)
                    {
                        // A ron opens only the winning triplet for fu and concealed-set yaku.
                        Group[] marked = [.. melds, .. groups];
                        marked[melds.Length + j] = g with { Open = !tsumo };
                        yield return new("regular", eye, marked, false);
                    }
                }
            }
            counts[eye] += 2;
        }
    }
}
