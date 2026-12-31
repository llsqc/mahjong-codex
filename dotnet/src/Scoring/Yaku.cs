using static MahjongCodex.Scoring.Shapes;

namespace MahjongCodex.Scoring;

public sealed record Yaku(string Name, int Value);

internal static class Patterns
{
    private static bool Triple(HashSet<int> starts) =>
        Enumerable.Range(0, 9).Any(i => starts.Contains(i) && starts.Contains(i + 9) && starts.Contains(i + 18));

    internal static (List<Yaku> Items, int Fu, int Limits) Count(Shape shape, int[] counts, int win,
        bool closed, bool tsumo, int seat, int wind, WinEvents events)
    {
        var (_, eye, groups, narrow) = shape;
        var runs = groups.Where(g => g.Run).Select(g => g.Start).ToArray();
        var starts = runs.ToHashSet();
        var sets = groups.Where(g => !g.Run).Select(g => g.Start).ToHashSet();
        int hidden = groups.Count(g => !g.Run && !g.Open), kans = groups.Count(g => g.Kan);
        var tiles = Enumerable.Range(0, 34).Where(i => counts[i] > 0).ToArray();
        var suits = tiles.Where(i => i < 27).Select(i => i / 9).Distinct().ToArray();
        bool honors = tiles.Any(i => i >= 27);
        int dragons = sets.Count(i => i >= 31), winds = sets.Count(i => i is >= 27 and <= 30);
        List<Yaku> items = [];
        void Add(string name, int value = 1) => items.Add(new(name, value));

        if (events.FirstDraw) Add(seat == 27 ? "天和" : "地和");
        if (shape.Kind == "kokushi") Add(narrow ? "国士无双十三面" : "国士无双", narrow ? 2 : 1);
        if (hidden == 4) Add(narrow ? "四暗刻单骑" : "四暗刻", narrow ? 2 : 1);
        if (kans == 4) Add("四杠子");
        if (dragons == 3) Add("大三元");
        if (winds == 4) Add("大四喜", 2);
        else if (winds == 3 && eye is >= 27 and <= 30) Add("小四喜");
        if (suits.Length == 0) Add("字一色");
        if (!honors && tiles.All(Outside)) Add("清老头");
        if (tiles.All(i => i is 19 or 20 or 21 or 23 or 25 or 32)) Add("绿一色");
        if (closed && !honors && suits.Length == 1 && kans == 0)
        {
            static int Needed(int i) => Outside(i) ? 3 : 1;
            if (Enumerable.Range(suits[0] * 9, 9).All(i => counts[i] >= Needed(i)))
            {
                bool pure = counts[win] > Needed(win);
                Add(pure ? "纯正九莲宝灯" : "九莲宝灯", pure ? 2 : 1);
            }
        }
        if (items.Count > 0) return (items, 0, items.Sum(y => y.Value));

        int bonus = closed ? 1 : 0;
        if (events.DoubleRiichi) Add("两立直", 2);
        else if (events.Riichi == true) Add("立直");
        if (events.Ippatsu) Add("一发");
        if (closed && tsumo) Add("门前清自摸和");
        if (events.Last) Add(tsumo ? "海底摸月" : "河底捞鱼");
        if (events.KanWin) Add(tsumo ? "岭上开花" : "抢杠");
        if (!tiles.Any(Outside)) Add("断幺九");
        if (suits.Length == 1) Add(honors ? "混一色" : "清一色", (honors ? 2 : 5) + bonus);
        if (tiles.All(Outside)) Add("混老头", 2);
        if (shape.Kind == "pairs")
        {
            Add("七对子", 2);
            return (items, 25, 0);
        }
        foreach (var (tile, name) in new[] { (seat, "自风"), (wind, "场风"), (31, "白"), (32, "发"), (33, "中") })
            if (sets.Contains(tile)) Add(name);
        if (dragons == 2 && eye >= 31) Add("小三元", 2);
        if (hidden == 3) Add("三暗刻", 2);
        if (kans == 3) Add("三杠子", 2);
        if (runs.Length == 0) Add("对对和", 2);
        if (Triple(sets)) Add("三色同刻", 2);
        if (Triple(starts)) Add("三色同顺", 1 + bonus);
        if (starts.Any(i => i % 9 == 0 && starts.Contains(i + 3) && starts.Contains(i + 6)))
            Add("一气通贯", 1 + bonus);
        if (runs.Length > 0 && Outside(eye) && sets.All(Outside) && runs.All(i => i % 9 is 0 or 6))
            Add(honors ? "混全带幺九" : "纯全带幺九", (honors ? 1 : 2) + bonus);
        int doubles = runs.GroupBy(i => i).Sum(g => g.Count() / 2);
        if (closed && doubles > 0) Add(doubles == 2 ? "二杯口" : "一杯口", doubles == 2 ? 3 : 1);

        int extra = 2 * new[] { narrow, eye >= 31, eye == seat, eye == wind }.Count(b => b);
        foreach (var g in groups.Where(g => !g.Run))
            extra += (g.Open ? 2 : 4) * (g.Kan ? 4 : 1) * (Outside(g.Start) ? 2 : 1);
        if (closed && extra == 0)
        {
            Add("平和");
            return (items, tsumo ? 20 : 30, 0);
        }
        int fu = 20 + extra + (tsumo ? 2 : closed ? 10 : 0);
        return (items, Math.Max(30, (fu + 9) / 10 * 10), 0);
    }
}
