using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;

namespace MahjongCodex.Desktop.Overlay;

// All mutations, including timer ticks and host commands, run on the UI thread.
public sealed class OverlayPresenter : IDisplaySink
{
    private readonly Dictionary<TableSourceKind, long> generations = [];
    private readonly HashSet<DecisionKey> retired = [];
    private IClock clock;
    private OverlayWindow? window;
    private DisplaySnapshot snapshot = new();
    private long? sequence;
    private DisplayMode? manual;
    private int signals;
    private bool closed;
    public DisplayCommands Commands { get; }
    public object? ComparisonContent { get; set; }
    public bool IsDemo => snapshot.Demo != null;
    public bool Expired { get; private set; }
    public bool Hidden { get; private set; }
    public DisplayMode Mode { get; private set; } = DisplayMode.Hidden;
    public OverlayPanel? Panel { get; private set; }
    public TimeSpan Remaining { get; private set; }
    public double Opacity => snapshot.Preferences?.Opacity is > 0 and <= 1 and var value ? value : 1;
    public event EventHandler? ModeChanged;

    public OverlayPresenter(DisplayCommands commands) : this(commands, new MonotonicClock(TimeProvider.System)) { }
    public OverlayPresenter(DisplayCommands commands, IClock clock)
    {
        Commands = commands;
        this.clock = clock;
    }

    // Attach before the first publication so deadlines use the original host clock.
    public void Attach(OverlayWindow target)
    {
        if (window != null || closed || generations.Count != 0 || IsDemo) throw new InvalidOperationException();
        target.Connect(this);
        window = target;
        clock = target.Model.Clock;
    }

    public void Present(DisplaySnapshot input)
    {
        if (closed) return;
        Tick();
        // Demo navigation is reversible. Never reset the live generation guard for a seek.
        var demo = input.Demo;
        var old = snapshot.Demo;
        if (demo != null && (demo.Mode == "other" ||
            demo.Mode == "call" && input.Turn is not { IsResponse: true }))
            input = input with { Turn = null };
        if (old?.MatchTitle != demo?.MatchTitle || old?.HandLabel != demo?.HandLabel ||
            old?.TurnNumber != demo?.TurnNumber || old?.Mode != demo?.Mode ||
            demo != null && input.Session != snapshot.Session)
        {
            snapshot = new();
            sequence = null;
            retired.Clear();
            ResetLayout();
            Expired = false;
            // Revoke the demo before a stale live generation can be rejected below.
            if (demo == null) Update(clock.Now);
        }
        if (input.Session != snapshot.Session)
        {
            if (input.Demo == null && input.Session is { } session)
            {
                if (session.Generation <= generations.GetValueOrDefault(session.Source)) return;
                generations[session.Source] = session.Generation;
            }
            sequence = null;
            retired.Clear();
        }
        else
        {
            if (!input.IsPlayback && input.Sequence < sequence) return;
            // Revocations must win even if they carry a previously retired turn.
            if (input.Ready && input.Turn is { } next)
            {
                if (next.Key.Session != input.Session) return;
                if (input.Sequence == sequence && retired.Contains(next.Key)) return;
                if (sequence != null && snapshot.Turn is { } active &&
                    (input.Sequence == null || input.Sequence == sequence) && active.Key != next.Key) return;
            }
        }
        sequence = input.Sequence ?? sequence;
        var now = clock.Now;
        var previous = snapshot.Turn;
        if (input.Turn is { } turn && previous?.Key == turn.Key)
        {
            if (previous.Deadline < turn.Deadline) turn = turn with { Deadline = previous.Deadline };
            input = input with { Turn = turn };
        }
        var current = (input with { Trial = null, History = null, SelectedHistory = null }).ForView(now);
        if (Hidden || current.Turn is { } t && retired.Contains(t.Key)) current = current.Revoke();
        if (previous != null && previous.Key != current.Turn?.Key && previous.Key.Session == input.Session)
            retired.Add(previous.Key);
        if (input.Turn is { } rejected && current.Turn == null && rejected.Key.Session == input.Session &&
            ((Hidden && input.Demo == null) || !input.Ready || now >= rejected.Deadline))
            retired.Add(rejected.Key);
        if (previous?.Key != current.Turn?.Key || current.Turn == null) ResetLayout();
        Expired = input.Turn is { } offered && (now >= offered.Deadline ||
            (Expired && current.Turn == null && retired.Contains(offered.Key)));
        snapshot = current;
        Update(now);
    }

    public void ToggleLayout()
    {
        Tick();
        if (snapshot.Turn is not { IsResponse: false }) return;
        manual = Mode == DisplayMode.Compact ? DisplayMode.Detailed : DisplayMode.Compact;
        Update(clock.Now);
    }

    public void ToggleVisibility()
    {
        if (!Hidden) Hide();
        else if (!closed)
        {
            Hidden = false;
            Update(clock.Now);
        }
    }

    public void Hide()
    {
        Hidden = true;
        Revoke();
    }

    internal void Close()
    {
        closed = true;
        window = null;
        Hide();
    }

    private void Revoke()
    {
        if ((!IsDemo || Expired) && snapshot.Turn is { } turn) retired.Add(turn.Key);
        snapshot = snapshot.Revoke();
        ResetLayout();
        Update(clock.Now);
    }

    private void ResetLayout()
    {
        manual = null;
        signals = 0;
    }

    public void Tick()
    {
        if (snapshot.Turn is not { } turn) return;
        var now = clock.Now;
        if (now >= turn.Deadline) { Expired = true; Revoke(); return; }
        Remaining = turn.Deadline - now;
        window?.Countdown(Remaining);
    }

    private void Update(TimeSpan now)
    {
        var previous = Mode;
        var turn = snapshot.Turn;
        if (turn != null && now >= turn.Deadline) { Expired = true; Revoke(); return; }
        Mode = Hidden ? DisplayMode.Hidden : snapshot.AutomaticMode(now);
        if (turn != null)
        {
            var active = snapshot.Split(now) ? 16 : 0;
            if (snapshot.Position is { Riichi: { } flags } p)
                for (int seat = 0; seat < flags.Length; seat++)
                    if (seat != p.Self && flags[seat] == true) active |= 1 << seat;
            if ((active & ~signals) != 0 || turn.IsResponse) manual = null;
            signals = active;
            Mode = manual ?? Mode;
        }
        Remaining = turn == null ? TimeSpan.Zero : turn.Deadline - now;
        Panel = Mode == DisplayMode.Hidden ? null : OverlayPanel.Create(snapshot, Mode, now);
        // Clear the window before notifying optional content on invalidation.
        window?.Render(this);
        if (ComparisonContent is IDisplaySink sink)
            sink.Present(!IsDemo && Mode == DisplayMode.Detailed ? snapshot : snapshot.Revoke());
        if (previous != Mode) ModeChanged?.Invoke(this, EventArgs.Empty);
    }
}
