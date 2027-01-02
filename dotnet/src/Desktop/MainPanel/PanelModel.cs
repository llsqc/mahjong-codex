using System.ComponentModel;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Desktop.Theme;
using MahjongCodex.Domain;
using GameAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.Desktop.MainPanel;

public sealed record PanelTile(Tile? Tile, bool Draw, TileMark Mark);
public sealed record PanelOption(string Label, TrialSelection Selection);

public sealed partial class PanelModel(ViewSlots slots, DisplayCommands commands) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed(string? name = null) => PropertyChanged?.Invoke(this, new(name));
    public ViewSlots Slots => slots;
    public DisplayCommands Commands => commands;
    public bool TopNavigation { get; private set; }
    public bool Stacked { get; private set; }
    public void Resize(double width)
    {
        ResizePage(width);
        bool top = width < 960;
        bool stacked = width - (top ? 0 : 184) - 48 - 20 < 680;
        if (top == TopNavigation && stacked == Stacked) return;
        TopNavigation = top;
        Stacked = stacked;
        Changed(nameof(TopNavigation));
        Changed(nameof(Stacked));
    }

    private DisplaySnapshot current = new();
    private DisplayTurn? Turn => current.Turn;
    private Suggestion? Primary => Turn?.Primary;
    public string Status => current switch
    {
        { Session: null } => "请选择来源并确认目标",
        { Connected: false } => "连接已断开，请重新确认目标",
        { TargetConfirmed: false } => "等待确认目标",
        { Live: false } => "已停止或暂停",
        { Focused: false } => "目标失焦，等待新局面",
        { Sync: SyncStatus.Desynchronized } => "已失同步，请重新选择",
        { Ready: false } => "等待可信开局",
        { Turn: null } => "等待下一次决策",
        _ when Turn!.IsResponse => "可应答",
        _ => "自己回合"
    };
    public string? HostStatus => current.Status;
    public string Source => current.Session?.Source switch
    {
        TableSourceKind.SteamVision => "Steam 视觉", TableSourceKind.AkagiLog => "Akagi 日志", TableSourceKind.AkagiDirect => "独立引擎", _ => "来源未绑定"
    };
    public string Sync => current.Sync switch
    {
        SyncStatus.Synchronized => "已同步", SyncStatus.Desynchronized => "已失同步", _ => "等待同步"
    };
    public string Target => current.Session != null && current.TargetConfirmed ? "目标已确认" : "目标未确认";
    public bool HasPosition => current.Position != null;
    public bool HasTurn => Turn != null;
    public bool HasTrial => current.Trial != null;
    public bool HasComparison => HasTurn && Slots.Comparison != null;
    public bool CanConfirm => Commands.ConfirmTarget != null;
    public bool CanStop => Commands.Stop != null;
    public bool CanSelect => Commands.SelectTrial != null;
    public bool CanReset => Commands.ResetTrial != null;
    public string Context
    {
        get
        {
            if (current.Position is not { } p) return "";
            var format = p.MatchFormat switch { "east_only" => "东风战", "hanchan" => "半庄战", _ => "赛制未知" };
            var wind = p.RoundWind switch { "E" => "东", "S" => "南", "W" => "西", "N" => "北", _ => "？" };
            return $"{format} · {wind}{"？一二三四"[p.RoundNumber ?? 0]}局 · {p.Honba?.ToString() ?? "？"} 本场 · {p.Scores[p.Self]?.ToString() ?? "？"} 点";
        }
    }
    public IReadOnlyList<PanelTile> DisplayTiles { get; private set; } = [];
    public IReadOnlyList<PanelTile> Tiles { get; private set; } = [];
    public IReadOnlyList<PanelOption> Options { get; private set; } = [];
    public string Heading => Turn?.IsResponse == true ? "合法应答" : "再选试打";
    public string Recommendation => Primary == null ? "等待本巡建议" : "首选 · " + Describe(Primary.Action);
    public string? Reason => Primary?.Reason;
    public string Origin => IsDemo && Primary != null ? "离线模拟建议" : Primary?.Source switch
    {
        AdviceSource.Cloud => "建议来自 Codex", AdviceSource.Akagi => "建议来自 Akagi",
        AdviceSource.Offline => "建议来自本地", _ => ""
    };
    public string Trial => current.Trial is { } t ? "试打 · " + Describe(t.Action) + "　首选保持不变" : "";
    public string Metrics { get; private set; } = "";
    public string Warning { get; private set; } = "";

    private bool expanded;
    public bool Expanded
    {
        get => expanded;
        set { expanded = value; Changed(nameof(Expanded)); }
    }

    // Present receives the host's At(clock.Now) result, including expiry and revoke broadcasts.
    public void Present(DisplaySnapshot snapshot)
    {
        var previous = current;
        current = !snapshot.Ready && !snapshot.IsPlayback ? snapshot.Revoke() : snapshot;
        if (Other || (Call && Turn?.IsResponse != true) || Turn is not { } turn || (!current.IsPlayback && turn.Key.Session != current.Session) || current.Position == null ||
            current.Position.Hand.Contains(null) || !turn.Legal.Complete || turn.Legal.Actions.IsDefaultOrEmpty ||
            !(turn.IsResponse || turn.IsSelfTurn == true))
            current = current with { Turn = null, Trial = null };
        else if (current.Trial is { } trial && (trial.Key != turn.Key || !turn.Allows(trial.Action)))
            current = current with { Trial = null };

        var signals = Signals(current);
        if (previous.Turn?.Key != Turn?.Key || signals != Signals(previous) ||
            previous.Preferences?.Layout != current.Preferences?.Layout || previous.Trial != current.Trial)
            expanded = HasTurn && (signals != 0 || HasTrial || current.Preferences?.Layout == BaseLayout.Detailed);

        // Keep existing item containers and keyboard focus across status-only refreshes.
        var tiles = BuildTiles();
        if (!Tiles.SequenceEqual(tiles))
        {
            Tiles = tiles;
            DisplayTiles = tiles.OrderBy(t => t.Draw)
                .ThenBy(t => t.Tile == null ? 4 : "mpsz".IndexOf(t.Tile.Code[1]))
                .ThenBy(t => t.Tile?.Base[0]).ToArray();
        }
        PanelOption[] options = Turn is { } t ? t.Legal.Actions.Select(a =>
            new PanelOption(Describe(a), new(t.Key, a))).ToArray() : [];
        if (!Options.SequenceEqual(options)) Options = options;
        Metrics = "";
        Warning = "";
        if (current.Position is { } position)
        {
            var row = Turn?.Candidates?.FirstOrDefault(c => Primary != null &&
                c.Action.Id == Primary.Action.Id && DisplayTurn.SameMove(c.Action, Primary.Action));
            List<string> facts = [];
            List<string> warnings = [];
            if (row?.Shanten is int distance) facts.Add($"向听数 {distance}");
            if (row?.UnseenUpper is int upper) facts.Add($"未见进张上限 {upper} 张");
            foreach (var (seat, name, offset) in new[] { (Opponent.Upper, "上家", 3),
                (Opponent.Across, "对家", 2), (Opponent.Lower, "下家", 1) })
            {
                if (position.Riichi?[(position.Self + offset) % 4] == true) warnings.Add(name + "立直");
                if (row?.Risks is { IsDefault: false } risks && risks.FirstOrDefault(r => r.Seat == seat) is { } risk)
                {
                    if (risk.Text != null) facts.Add(name + " " + risk.Text);
                    if (risk.Estimate != null) facts.Add(name + "估计 " + risk.Estimate);
                }
            }
            Metrics = string.Join("　", facts);
            Warning = string.Join("　", warnings);
        }
        Changed();
    }

    private static int Signals(DisplaySnapshot s)
    {
        if (s.Turn is not { } t) return 0;
        int flags = t.IsResponse ? 1 : 0;
        if (t.Codex != null && t.Akagi != null && !DisplayTurn.SameMove(t.Codex.Action, t.Akagi.Action))
            flags |= 2;
        if (s.Position is { Riichi: { } seats } p)
            for (int i = 0; i < seats.Length; i++)
                if (i != p.Self && seats[i] == true) flags |= 4 << i;
        return flags;
    }

    private PanelTile[] BuildTiles()
    {
        if (current.Position is not { } p) return [];
        int draw = p.Draw == null ? -1 : p.Hand.LastIndexOf(p.Draw);
        var tiles = p.Hand.Select((tile, index) => new PanelTile(tile, index == draw, TileMark.None)).ToArray();
        void Mark(GameAction? action, TileMark mark)
        {
            if (action?.Move is not { Tsumogiri: bool drawn, Tile: { } tile }) return;
            int index = Array.FindIndex(tiles, t => t.Tile == tile && t.Draw == drawn);
            if (index >= 0) tiles[index] = tiles[index] with { Mark = mark };
        }
        Mark(current.Trial?.Action, TileMark.Candidate);
        Mark(Primary?.Action, TileMark.Primary);
        return tiles;
    }

    private static string Describe(GameAction action)
    {
        var m = action.Move;
        string label = m.Kind switch
        {
            "discard" => "打", "riichi" => "立直打", "chi" => "吃", "pon" => "碰", "pass" => "过",
            "ankan" => "暗杠", "kakan" => "加杠", "daiminkan" => "大明杠",
            "ron" => "荣和", "tsumo" => "自摸", _ => "未知动作"
        };
        if (m.Tile != null) label += " " + TileLabel.Describe(m.Tile).Name;
        if (!m.Consumed.IsEmpty) label += " 用 " + string.Join("、", m.Consumed.Select(t => TileLabel.Describe(t).Name));
        if (m.Tsumogiri is bool drawn) label += drawn ? " 摸切" : " 手切";
        if (m.Target is int target) label += $"（座位 {target}）";
        return label;
    }
}
