using MahjongCodex.Domain;

namespace MahjongCodex.Strategy;

internal sealed class RiskModel
{
    private readonly State state;
    private readonly IReadOnlyDictionary<string, int> visible;
    private readonly Dictionary<string, int> dora;
    private readonly Dictionary<int, MeldInfo> info;

    internal RiskModel(State state, IEnumerable<Opponent> players, IReadOnlyDictionary<string, int> visible)
    {
        this.state = state;
        this.visible = visible;
        dora = state.DoraIndicators.OfType<Tile>().Select(t => Next(t.Base)).CountBy(t => t).ToDictionary();
        info = players.ToDictionary(p => p.Actor, Melds);
    }

    private static string Next(string code)
    {
        int n = code[0] - '0';
        int next = code[1] == 'z' ? n switch { 4 => 1, 7 => 5, _ => n + 1 } : n % 9 + 1;
        return $"{next}{code[1]}";
    }

    private int Bonus(Tile tile) => dora.GetValueOrDefault(tile.Base) + (tile.Code[0] == '0' ? 1 : 0);

    private record MeldInfo(int Open, int Bonus, int Han, int Fu, char? Flush);

    private MeldInfo Melds(Opponent p)
    {
        int open = 0, bonus = 0, kans = 0, fu = 0, han = 0;
        var suits = new HashSet<char>();
        foreach (var group in state.Melds[p.Actor])
        {
            foreach (var tile in group.Consumed.Append(group.Tile).OfType<Tile>())
            {
                bonus += Bonus(tile);
                if (tile.Code[1] != 'z') suits.Add(tile.Code[1]);
            }
            bool exposed = group.Kind != "ankan";
            if (exposed) open++;
            if (group.Kind == "chi") continue;
            var code = group.Consumed[0].Base;
            bool kan = group.Kind != "pon";
            if (kan) kans++;
            fu += (exposed ? 2 : 4) * (kan ? 4 : 1) * (code[1] == 'z' || code[0] is '1' or '9' ? 2 : 1);
            if (code[1] != 'z') continue;
            if (code[0] >= '5') han++;
            if (state.Dealer is int dealer && code[0] == '1' + (p.Actor - dealer + 4) % 4) han++;
            if (state.RoundWind is string wind && code[0] == '1' + "ESWN".IndexOf(wind)) han++;
        }
        if (open > 0 && p.Riichi == true) throw new ContractException("open_riichi");
        fu += open > 0 ? 20 : 30;
        return new(open, bonus, kans switch { 4 => 13, 3 => han + 2, _ => han },
            Math.Max(30, (fu + 9) / 10 * 10), open >= 2 && suits.Count == 1 ? suits.Single() : null);
    }

    internal (string Exact, string Estimate) Assess(Opponent p, Tile tile)
    {
        var m = info[p.Actor];
        var code = tile.Base;
        int n = code[0] - '0', bonus = Bonus(tile);
        char suit = code[1];
        bool safe = p.Genbutsu(code);
        var suji = new List<string>();
        var walls = new List<string>();
        var routes = new List<int>();
        foreach (int step in new[] { -1, 1 })
        {
            int end = n + 3 * step;
            if (suit == 'z' || end is < 1 or > 9) continue;
            string other = $"{end}{suit}";
            bool blocked = p.Genbutsu(other);
            if (blocked) suji.Add(other);
            int strength = blocked ? 4 : 0;
            for (int k = 1; k <= 2; k++)
            {
                string part = $"{n + k * step}{suit}";
                int seen = visible[part];
                if (seen >= 3) walls.Add($"{part}见{seen}({(seen == 4 ? "No" : "One")} Chance)");
                strength = Math.Max(strength, seen);
            }
            routes.Add(strength);
        }

        bool? dealer = state.Dealer == null ? null : state.Dealer == p.Actor;
        string seat = dealer switch { true => "庄", false => "闲", null => "庄闲未知" };
        string status = p.Riichi switch { true => "立直", false => "未立直", null => "立直未知" };
        string early = state.HistoryComplete != true ? "未知" : p.River.IsEmpty ? "无" : string.Join(" ", p.River.Take(6));
        bool known = !state.DoraIndicators.IsEmpty && !state.DoraIndicators.Contains(null);
        int reserve = state.Hand.OfType<Tile>().Count(t => p.Genbutsu(t.Code)) - (safe ? 1 : 0);
        static string Show(List<string> items) => items.Count == 0 ? "未见" : string.Join(" ", items);
        string exact = $"{seat}，{status}，明副露{m.Open}组，前六舍{early}，宣言牌{p.Declaration ?? "未确认"}。" +
            $"舍{tile.Code}，同种可见{visible[code]}张，{(safe ? "现物" : "未确认现物")}，筋端{Show(suji)}，" +
            $"壁{Show(walls)}。按赤宝规则已知组牌宝牌{m.Bonus}番，舍牌宝牌{bonus}番，" +
            $"{(known ? "所列指示牌已知" : "指示牌有缺失")}。余手已确认现物{reserve}张（不计出牌限制）。";

        int level = 1;
        var reasons = new List<string>();
        void Add(string reason, int change) { level += change; reasons.Add(reason); }
        if (safe) Add("该家振听限制", 0);
        else
        {
            if (p.Riichi == true) Add("立直", 2);
            else if (m.Open >= 2) Add("多副露", 1);
            if (p.Declaration != null && suit != 'z' && p.Declaration[1] == suit &&
                Math.Abs(new Tile(p.Declaration).Base[0] - code[0]) <= 2) Add("宣言牌附近", 1);
            if (m.Flush != null) Add($"疑似{m.Flush}染手", suit == m.Flush || suit == 'z' ? 1 : 0);
            if (bonus > 0) Add("宝牌", 1);
            if (routes.Count == 0)
            {
                if (visible[code] >= 3) Add("字牌多见", -1);
            }
            else if (routes.Min() >= 4) Add("筋或壁限制全部两面", -2);
            else if (routes.Min() == 3) Add("剩余两面受限", -1);
            else if (routes.Max() >= 3) Add("仅部分两面受限", 0);
            else if (n is >= 4 and <= 6) Add("中张无筋", 1);
        }

        int low = Math.Max(1, m.Han + (p.Riichi == true ? 1 : 0)) + m.Bonus + (safe ? 0 : bonus);
        int high = low + (m.Flush != null || p.Riichi != false ? 3 : 2);
        int min = Placement.Payment(Placement.Basic(low, m.Fu), dealer == true ? 6 : 4);
        int max = Placement.Payment(Placement.Basic(high, m.Fu + 20), dealer == false ? 4 : 6);
        string danger = safe ? "现物" : level <= 0 ? "低" : level >= 3 ? "高" : "中";
        string why = reasons.Count == 0 ? "缺少强信号" : string.Join("、", reasons);
        return (exact, $"放铳危险度{danger}（{why}）。假设该家以{(safe ? "其他牌" : "此牌")}荣和，参考打点{min}–{max}点，不含本场，非上下限。");
    }
}
