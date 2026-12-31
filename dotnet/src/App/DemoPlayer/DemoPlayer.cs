using System.Collections.Immutable;

namespace MahjongCodex.App.Demo;

public interface IPlaybackTimer
{
    event EventHandler Tick;
    void Start();
    void Stop();
}

// All transitions, including ticks, run on the UI thread. No WPF dependency.
public sealed class DemoPlayer : IDisposable
{
    private readonly ImmutableArray<DemoMatch> matches;
    private readonly IPlaybackTimer timer;
    private bool disposed;

    public DemoPlayer(ImmutableArray<DemoMatch> matches, IPlaybackTimer timer)
    {
        if (matches.IsDefaultOrEmpty || matches.Any(m => m.Hands.IsDefaultOrEmpty ||
            m.Hands.Any(h => h.Turns.IsDefaultOrEmpty)))
            throw new ArgumentException("演示牌谱缺少可播放的巡目", nameof(matches));

        this.matches = matches;
        this.timer = timer;
        MatchLabels = [.. matches.Select((m, i) =>
            $"{i + 1:00}   {Format(m.Format)}  ·  {m.Title}")];
        ResetMatch();
        timer.Tick += OnTick;
    }

    private static string Format(string format) => format switch
    {
        "east_only" => "东风战", "hanchan" => "半庄战", _ => "未知赛制"
    };

    public event EventHandler? Changed;
    public ImmutableArray<string> MatchLabels { get; }
    public ImmutableArray<string> HandLabels { get; private set; }
    public int MatchIndex { get; private set; }
    public int HandIndex { get; private set; }
    public int TurnIndex { get; private set; }
    public DemoMatch Match => matches[MatchIndex];
    public DemoHand Hand => Match.Hands[HandIndex];
    public DemoTurn Turn => Hand.Turns[TurnIndex];
    public int Last => Hand.Turns.Length - 1;
    public bool Playing { get; private set; }
    public bool CanPlay => Last > 0 && !disposed;
    public bool CanBack => TurnIndex > 0 && !disposed;
    public bool CanForward => TurnIndex < Last && !disposed;
    public string PlayLabel => Playing ? "暂停" : CanPlay && !CanForward ? "重播" : "播放";
    public DemoFrame Frame { get; private set; } = null!;

    public void SelectMatch(int index)
    {
        if (disposed || index < 0 || index >= matches.Length || index == MatchIndex) return;
        MatchIndex = index;
        HandIndex = 0;
        ResetMatch();
    }

    private void ResetMatch()
    {
        HandLabels = [.. Match.Hands.Select((h, i) => $"{i + 1:00}   {h.Label}")];
        Seek(0);
    }

    public void SelectHand(int index)
    {
        if (disposed || index < 0 || index >= Match.Hands.Length || index == HandIndex) return;
        HandIndex = index;
        Seek(0);
    }

    public void Seek(int index)
    {
        if (disposed) return;
        Stop();
        MoveTo(Math.Clamp(index, 0, Last));
    }

    public void Pause()
    {
        if (!Playing) return;
        Stop();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Toggle()
    {
        if (!CanPlay) return;
        if (Playing) { Pause(); return; }
        Playing = true;
        timer.Start();
        MoveTo(CanForward ? TurnIndex : 0);
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (Playing && CanForward) MoveTo(TurnIndex + 1);
    }

    private void MoveTo(int index)
    {
        TurnIndex = index;
        if (!CanForward) Stop();
        Frame = DemoFrame.Create(Match, Hand, Turn, TurnIndex);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Stop()
    {
        if (!Playing) return;
        Playing = false;
        timer.Stop();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Stop();
        timer.Tick -= OnTick;
    }
}
