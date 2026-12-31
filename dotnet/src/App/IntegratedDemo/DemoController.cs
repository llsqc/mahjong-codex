using System.Collections.Immutable;
using System.Windows.Input;
using MahjongCodex.App.Demo;
using MahjongCodex.Desktop.Preferences;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using MahjongCodex.Scoring;

namespace MahjongCodex.App.IntegratedDemo;

// Owned by the UI dispatcher. Only the caller supplies ticks and handles window requests.
public sealed partial class DemoController : IDisposable
{
    private readonly Pulse pulse = new();
    private readonly IClock clock;
    private int indexedMatch = -1;
    private readonly Dictionary<HistoryKey, (int Hand, int Turn, DemoEvidence Evidence)> index = [];
    private ImmutableArray<HistoryEntry> history;
    private bool selecting;
    private bool disposed;
    private string mode = "self";
    private string exercise = "chi";
    private long revision;
    internal DemoPlayer Player { get; }
    public DisplaySnapshot Current { get; private set; } = new() { Preferences = PreferenceRules.Defaults };
    public DisplayCommands Commands { get; }
    public event EventHandler? Changed;
    public event EventHandler? HomeRequested;
    public event EventHandler? OverlayRequested;

    public DemoController(ImmutableArray<DemoMatch> matches, IClock clock)
    {
        this.matches = matches;
        this.clock = clock;
        Player = new(matches, pulse);
        Player.Changed += Refresh;
        Commands = new(
            SelectTrial: new Command(p =>
            {
                if (!disposed && p is TrialSelection t && Preview.ForPanel(Current, clock.Now).Turn is { } turn &&
                    t.Key == turn.Key && turn.Allows(t.Action)) Publish(Current with { Trial = t });
            }),
            ResetTrial: new Command(_ => Publish(Current with { Trial = null })),
            SelectHistory: new Command(SelectHistory),
            SavePreferences: new Command(p => { if (p is DisplayPreferences value) SetPreferences(value); }),
            DemoCommand: new Command(Execute));
        Refresh();
    }

    public void SelectMatch(int index) { if (run == null) Player.SelectMatch(index); }
    public void SelectHand(int index) { if (run == null) Player.SelectHand(index); }
    public void Seek(int index) { if (run == null) Player.Seek(index); }
    public void Tick()
    {
        if (run == null) pulse.Step();
        else if (!paused) Advance();
    }
    internal Action<DisplayPreferences>? PersistPreferences { get; set; }

    public void SetPreferences(DisplayPreferences value)
    {
        if (disposed) return;
        PersistPreferences?.Invoke(value);
        Publish(Current with { Preferences = value });
    }

    private void Execute(object? parameter)
    {
        if (disposed) return;
        if (HandleMatch(parameter)) return;
        switch (parameter)
        {
            case "home": HomeRequested?.Invoke(this, EventArgs.Empty); break;
            case "overlay": OverlayRequested?.Invoke(this, EventArgs.Empty); break;
            case "play": Player.Toggle(); break;
            case "next":
                if (Player.CanForward) Player.Seek(Player.TurnIndex + 1);
                else Player.SelectHand((Player.HandIndex + 1) % Player.Match.Hands.Length);
                break;
            case "chi" or "pon" or "daiminkan" when mode == "call":
                exercise = (string)parameter;
                Render();
                break;
            case "self" or "other" or "call":
                selecting = true;
                try { Player.Pause(); }
                finally { selecting = false; }
                mode = (string)parameter;
                Render();
                break;
        }
    }

    private void SelectHistory(object? parameter)
    {
        if (disposed || run != null || Current.History is not { Length: > 0 } || parameter is not HistoryKey key || !index.TryGetValue(key, out var target)) return;
        // Selecting a hand seeks to zero. Never publish that intermediate position.
        selecting = true;
        try
        {
            Player.SelectHand(target.Hand);
            Player.Seek(target.Turn);
        }
        finally { selecting = false; }
        Refresh();
    }

    private void Refresh(object? sender = null, EventArgs? args = null)
    {
        if (disposed || selecting) return;
        MatchNotice = "";
        completed = false;
        if (indexedMatch != Player.MatchIndex)
        {
            index.Clear();
            var rules = new Rules();
            var entries = ImmutableArray.CreateBuilder<HistoryEntry>();
            foreach (var (hand, h) in Player.Match.Hands.Select((hand, h) => (hand, h)))
            foreach (var (turn, t) in hand.Turns.Select((turn, t) => (turn, t)))
            {
                var evidence = DemoEvidence.Read(turn, rules);
                index.Add(turn.Entry.Key, (h, t, evidence));
                entries.Add(evidence.Entry);
            }
            history = entries.ToImmutable();
            indexedMatch = Player.MatchIndex;
        }
        mode = "self";
        Render();
    }

    private void Render()
    {
        var key = Player.Turn.Entry.Key;
        var evidence = index[key].Evidence;
        var active = run != null;
        var self = mode == "self" && !(active && paused);
        // Free-form replay notes can describe the recorded move. Only project verified actions.
        if (active) evidence = evidence with { Entry = evidence.Entry with { Reason = "依据本巡可见手牌的离线模拟建议" } };
        var decision = new DecisionKey(new(evidence.Entry.Source, key.Generation),
            $"{Player.Match.Id}/{key.HandInstance}/{++revision}");
        var frame = Player.Frame;
        var title = active ? $"第 {Player.MatchIndex + 1:00} 场 · {(Player.Match.Format == "east_only" ? "东风战" : "半庄战")}"
            : Player.MatchLabels[Player.MatchIndex];
        var demo = new DemoStatus(title, Player.Hand.Label,
            Player.TurnIndex + 1, active ? null : frame.Settlement, active ? null : frame.Final,
            active ? !paused : Player.Playing, mode,
            self ? DemoEvidence.Label(evidence.Akagi) : null,
            self ? DemoEvidence.Label(evidence.Codex) : null,
            self && !active ? frame.Played : null, self ? evidence.Entry.Reason : null) { Exercise = mode == "call" ? exercise : null };
        Publish(new()
        {
            Demo = demo, Sequence = Player.Turn.Seq, Position = evidence.Entry.Position,
            Turn = self ? evidence.Project(decision, clock.Now) : null,
            History = active ? [] : history, SelectedHistory = active ? null : key, Preferences = Current.Preferences,
            Status = "合成牌谱 · 离线演示，未连接游戏或模型"
        });
    }

    private void Publish(DisplaySnapshot value)
    {
        if (disposed) return;
        Current = value;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        ReleaseRun();
        ReviewRequested = null;
        Player.Changed -= Refresh;
        Player.Dispose();
        Changed = HomeRequested = OverlayRequested = null;
    }

    private sealed class Pulse : IPlaybackTimer
    {
        public event EventHandler? Tick;
        private bool running;
        public void Start() => running = true;
        public void Stop() => running = false;
        public void Step() { if (running) Tick?.Invoke(this, EventArgs.Empty); }
    }

    private sealed class Command(Action<object?> execute) : ICommand
    {
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => execute(parameter);
        public event EventHandler? CanExecuteChanged { add { } remove { } }
    }
}
