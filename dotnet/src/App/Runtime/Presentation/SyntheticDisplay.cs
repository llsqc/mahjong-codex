using System.Collections.Immutable;
using MahjongCodex.App.Runtime.Contracts;
using MahjongCodex.Desktop.Preferences;
using MahjongCodex.Desktop.Overlay;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;

namespace MahjongCodex.App.Runtime.Presentation;

// One dispatcher and one 223 session for the lifetime of this projection.
public sealed class SyntheticDisplay(IClock clock) : ISessionDisplay
{
    private readonly HashSet<DecisionKey> retired = [];
    private ImmutableArray<HistoryEntry> history = [];
    private HistoryKey? selected;
    private long generation;
    private bool accepting;
    private DisplaySnapshot current = new();
    public DisplaySnapshot Current => current;
    public event System.Action<DisplaySnapshot>? Changed;
    public OverlayPresenter Overlay { get; } = new(new(), clock);

    public void Select()
    {
        Clear("等待可信开局");
        accepting = true;
    }

    public void Clear(string status)
    {
        accepting = false;
        retired.Clear();
        history = [];
        selected = null;
        Publish(new() { Preferences = current.Preferences, Status = status });
    }

    public void Present(DisplaySnapshot input)
    {
        if (input.Demo != null) return;
        if (input.Session == null)
        {
            if (current.Session == null) Publish(current with { Preferences = input.Preferences });
            return;
        }
        if (!accepting || input.Session.Source != TableSourceKind.AkagiLog) return;
        if (current.Session == null)
        {
            if (input.Session.Generation <= generation) return;
            generation = input.Session.Generation;
        }
        else if (input.Session != current.Session || input.Sequence < current.Sequence) return;

        if (input.Turn is { } offered && current.Turn is { } previous && previous.Key == offered.Key &&
            offered.Deadline > previous.Deadline)
            input = input with { Turn = offered with { Deadline = previous.Deadline } };
        var frame = input.At(clock.Now);
        if (frame.Turn is { } turn && (retired.Contains(turn.Key) ||
            current.Turn is { } active && active.Key != turn.Key && input.Sequence == current.Sequence)) return;
        if (current.Turn is { } old && old.Key != frame.Turn?.Key) retired.Add(old.Key);
        if (input.Turn != null && frame.Turn == null)
        {
            retired.Add(input.Turn.Key);
            frame = frame.Revoke() with { Live = false };
        }
        if (frame.Turn != null) Record(frame);
        Publish(frame);
    }

    // The tracker supplies match/hand/source-sequence. Count observed decision
    // windows per hand, never treat the source sequence as a turn or a play.
    private void Record(DisplaySnapshot frame)
    {
        var turn = frame.Turn!;
        if (turn.Key.DecisionId.Split('/') is not [var match, var hand, _]) return;
        var instance = match + "/" + hand;
        var primary = turn.Primary;
        if (current.Turn?.Key != turn.Key)
        {
            var number = history.LastOrDefault()?.Key is { } last && last.HandInstance == instance
                ? last.Turn + 1 : 1;
            if (history.Length == 256)
            {
                if (selected == history[0].Key) selected = null;
                history = history.RemoveAt(0);
            }
            history = history.Add(new(new(generation, instance, number), turn.Key.Session.Source, frame.Position));
        }
        if (primary != null && history.Length > 0 && history[^1].Recommended == null)
            history = history.SetItem(history.Length - 1, history[^1] with
            {
                Recommended = primary.Action, Origin = primary.Source, Reason = primary.Reason
            });
    }

    public void Choose(HistoryKey key)
    {
        if (!history.Any(row => row.Key == key)) return;
        selected = key;
        Tick();
        Publish(current);
    }

    public void Revoke(TableSession session, DecisionKey? key, RevocationReason reason)
    {
        if (current.Session != session || key != null && current.Turn?.Key != key) return;
        if (key == null)
        {
            Clear(reason switch
            {
                RevocationReason.Disconnected => "已断开，请重新选择",
                RevocationReason.LostFocus => "失焦已停止，请重新选择",
                _ => "已停止，请重新选择"
            });
            return;
        }
        retired.Add(key);
        Publish(current.Revoke() with { Live = false, Status = reason switch
        {
            RevocationReason.Expired => "建议已过期",
            RevocationReason.Reset => "失同步，等待可信开局",
            _ => "等待下一次决策"
        }});
    }

    private void Publish(DisplaySnapshot frame)
    {
        current = frame with { History = history, SelectedHistory = selected };
        if (!Overlay.Hidden) Overlay.Present(current with { Status = "合成联调" });
        Changed?.Invoke(current);
    }

    public bool Shortcut(string key)
    {
        var prefs = current.Preferences ?? PreferenceRules.Defaults;
        if (key == prefs.HideKey) Overlay.Hide();
        else if (key == prefs.ToggleVisibilityKey || key == prefs.ToggleLayoutKey && Overlay.Hidden)
        {
            Overlay.ToggleVisibility();
            if (!Overlay.Hidden) Overlay.Present(current.At(clock.Now) with { Status = "合成联调" });
        }
        else if (key == prefs.ToggleLayoutKey) Overlay.ToggleLayout();
        else return false;
        return true;
    }

    public void Tick()
    {
        if (current.Turn is { } turn && clock.Now >= turn.Deadline)
            Revoke(turn.Key.Session, turn.Key, RevocationReason.Expired);
        Overlay.Tick();
    }
}
