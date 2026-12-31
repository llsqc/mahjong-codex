using System.Collections.Immutable;
using System.ComponentModel;
using System.Windows.Input;
using MahjongCodex.Desktop;
using MahjongCodex.Desktop.Overlay;
using MahjongCodex.Desktop.Preferences;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;

namespace MahjongCodex.App.UI;

// Dispatcher-owned. The shell owns the per-decision port and performs final validation.
public sealed class DesktopSession : IDisposable
{
    private readonly ShellViewModel shell;
    private readonly IClock clock;
    private readonly string settings;
    private IHotkeyRegistrar? registrar;
    private Func<bool>? editing;
    private PreferenceHotkeys? keys;
    private bool keyFailure;
    private readonly List<IDisplaySink> views = [];
    private readonly HashSet<DecisionKey> retired = [];
    private long sequence = -1;
    private TableSnapshot? observation;
    private Func<bool>? stillActive;
    private CancellationTokenSource? work;
    private Task<ImmutableArray<CandidateEvidence>>? analysis;
    private Advice? pending;
    private TimeSpan seen;
    private IAdviceView? port;
    private bool disposed;
    private long replayVersion;
    public DisplaySnapshot Current { get; private set; }
    public DisplayCommands Commands { get; }
    public OverlayPresenter Overlay { get; }

    public DesktopSession(ShellViewModel shell, IClock clock, string settings, Func<Task> stop)
    {
        this.shell = shell;
        this.clock = clock;
        this.settings = settings;
        Current = new() { Status = "离线模式，真实来源已关闭。" };
        try { Current = Current with { Preferences = DesktopSettings.Load(settings).ToPreferences() }; }
        catch (SettingsException)
        {
            Current = Current with { Status = "配置无法读取，原文件已保留。请检查配置。", Preferences = PreferenceRules.Defaults };
        }
        Commands = new(
            ConfirmTarget: new Command(p =>
            {
                if (p is TableSourceKind source) Publish(Current with { Status = StartupPolicy.Disabled(source) });
            }),
            Stop: new Command(async _ => await stop()),
            ToggleLayout: new Command(_ => Overlay!.ToggleLayout()),
            ToggleVisibility: new Command(_ => ToggleVisibility()),
            Hide: new Command(_ => Hide()),
            SelectTrial: new Command(p =>
            {
                if (p is TrialSelection t && Current.Turn is { } turn && t.Key == turn.Key && turn.Allows(t.Action))
                    Publish(Current with { Trial = t });
            }),
            ResetTrial: new Command(_ => Publish(Current with { Trial = null })),
            SelectHistory: new Command(p =>
            {
                if (p is HistoryKey k && Current.History?.Any(e => e.Key == k) == true)
                    Publish(Current with { SelectedHistory = k });
            }),
            SavePreferences: new Command(Save));
        Overlay = new(Commands, clock);
        shell.PropertyChanged += Changed;
    }

    private void Hide()
    {
        Overlay.Hide();
        shell.Clear();
    }

    private void ToggleVisibility()
    {
        if (Overlay.Hidden) Overlay.ToggleVisibility();
        else Hide();
    }

    public void Attach(params IDisplaySink[] sinks)
    {
        views.AddRange(sinks);
        Publish(Current);
    }

    private void Save(object? value)
    {
        if (value is not DisplayPreferences p) throw new SettingsException("invalid_preferences");
        ObjectDisposedException.ThrowIf(disposed, this);
        p = PreferenceRules.Validate(p);
        var previous = Current.Preferences!;
        bool replace = keys != null && (p.ToggleLayoutKey, p.ToggleVisibilityKey, p.HideKey) !=
            (previous.ToggleLayoutKey, previous.ToggleVisibilityKey, previous.HideKey);
        DisplayPreferences saved;
        try
        {
            if (replace)
            {
                ReleaseKeys();
                if (keyFailure) throw new SettingsException("key_conflict");
                RegisterKeys(p);
            }
            saved = DesktopSettings.SavePreferences(settings, p).ToPreferences();
        }
        catch (SettingsException)
        {
            if (replace)
            {
                ReleaseKeys();
                TryRegisterKeys(previous);
            }
            throw;
        }
        Publish(Current with { Preferences = saved, Status = "偏好已保存，启动前仍需确认目标。" });
    }

    // Explicit opt-in only. Startup supplies no global registrar.
    public void EnableShortcuts(IHotkeyRegistrar provider, Func<bool> isEditing)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ReleaseKeys();
        registrar = provider;
        editing = isEditing;
        TryRegisterKeys(Current.Preferences!);
    }

    private void RegisterKeys(DisplayPreferences preferences)
    {
        if (registrar == null || keyFailure || Current.Turn is not { } turn || !Valid(turn)) return;
        keys = new(registrar, preferences, Commands, () => !disposed && Current.Ready &&
            Current.Turn?.Key == turn.Key && Valid(turn) && editing?.Invoke() == false);
    }

    private void TryRegisterKeys(DisplayPreferences preferences)
    {
        try { RegisterKeys(preferences); }
        catch (SettingsException) { Current = Current with { Status = "快捷键冲突，未启用。" }; }
        catch (AggregateException) { keyFailure = true; }
    }

    private void ReleaseKeys()
    {
        try { keys?.Dispose(); }
        catch (AggregateException) { keyFailure = true; }
        finally { keys = null; }
    }

    public async Task<ReplayIndex?> ReviewAsync(string matchId, string format,
        IReadOnlyList<System.Text.Json.JsonElement> events, CancellationToken token = default)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var version = ++replayVersion;
        Publish(Current with { History = null, SelectedHistory = null });
        var index = await Task.Run(() => ReplayIndex.ReadAsync(matchId, format, events, token), token);
        if (disposed || version != replayVersion || token.IsCancellationRequested) return null;
        Publish(Current with { History = index.Entries, SelectedHistory = index.Entries.FirstOrDefault()?.Key });
        return index;
    }

    public IAdviceView? Begin(TableSnapshot view, TimeSpan firstSeen, CancellationToken token,
        Func<bool>? isActive = null)
    {
        if (disposed || shell.Session != view.Session || view.Sequence <= sequence) return null;
        sequence = view.Sequence;
        ClearTurn();
        var accepted = shell.Begin(view, token);
        var next = Current.Revoke() with
        {
            Sequence = sequence, Sync = view.Sync, Live = view.Live, Position = view.State,
            Status = shell.Status
        };
        if (view.Key == null)
        {
            Publish(next);
            return null;
        }
        if (accepted == null || firstSeen < TimeSpan.Zero || firstSeen > clock.Now ||
            view.Deadline - firstSeen > TimeSpan.FromSeconds(5) || retired.Contains(view.Key) ||
            !view.Legal!.Reasons.IsDefaultOrEmpty)
        {
            Publish(next.Revoke());
            return null;
        }

        seen = firstSeen;
        observation = view;
        stillActive = isActive;
        port = accepted;
        work = CancellationTokenSource.CreateLinkedTokenSource(token);
        var cancel = work.Token;
        var turn = new DisplayTurn(view.Key, view.Deadline, view.Legal,
            IsSelfTurn: view.State!.EffectiveCount == 14);
        analysis = Task.Run(() => TurnEvidence.Candidates(view, clock, cancel), cancel);
        Publish(next with { Turn = turn });
        return port;
    }

    public void Deliver(IAdviceView? target, Advice result)
    {
        Tick();
        if (target == null || target != port || Current.Turn?.Key != result.Key ||
            pending != null || shell.Panel != null) return;
        if (observation == null || work == null ||
            TurnEvidence.Accept(Current.Turn, observation, result, seen, clock, work.Token).Primary == null) return;
        pending = result;
        target.Show(result);
    }

    private void Changed(object? sender, PropertyChangedEventArgs args)
    {
        if (Current.Session != shell.Session)
        {
            ClearTurn();
            sequence = -1;
            retired.Clear();
        }
        if (!shell.HasTurn) ClearTurn();
        var next = Current with
        {
            Session = shell.Session, Connected = shell.Session != null, TargetConfirmed = shell.Session != null,
            Focused = shell.Focused && !shell.Hidden && !shell.Paused, Sync = shell.Sync,
            Status = shell.Status, Sequence = sequence < 0 ? null : sequence
        };
        if (!shell.HasTurn) next = next.Revoke() with { Live = false };
        else if (shell.Panel != null && pending != null && next.Turn is { Primary: null } turn &&
            observation != null && work != null)
        {
            next = next with { Turn = TurnEvidence.Accept(turn, observation, pending, seen, clock, work.Token) };
            pending = null;
        }
        Publish(next);
    }

    private void ClearTurn()
    {
        if (observation?.Key is { } key) retired.Add(key);
        ReleaseKeys();
        observation = null;
        stillActive = null;
        pending = null;
        port = null;
        analysis = null;
        work?.Cancel();
        work?.Dispose();
        work = null;
    }

    public void Tick()
    {
        if (disposed) return;
        shell.Expire();
        if (Current.Turn is not { } turn) return;
        if (analysis is { IsCompleted: true } done)
        {
            analysis = null;
            if (done.IsCompletedSuccessfully) turn = turn with { Candidates = done.Result };
            else _ = done.Exception;
            Publish(Current with { Turn = turn });
        }
        else if (!Valid(turn)) Publish(Current);
        Overlay.Tick();
    }

    private bool Valid(DisplayTurn turn) => shell.HasTurn && shell.Focused && !shell.Paused && !shell.Hidden &&
        shell.Session == turn.Key.Session && work != null &&
        observation?.IsCurrent(turn.Key, clock, work.Token) == true && stillActive?.Invoke() != false;

    private void Publish(DisplaySnapshot input)
    {
        if (disposed) return;
        if (input.Turn is { } t && !Valid(t)) input = input.Revoke() with { Live = false };
        Current = input.At(clock.Now);
        if (Current.Turn == null && observation != null)
        {
            ClearTurn();
            Current = Current.Revoke();
        }
        if (keys == null && Current.Turn != null) TryRegisterKeys(Current.Preferences!);
        if (keyFailure) Current = Current with { Status = "快捷键释放失败，已暂停快捷键。请退出应用。" };
        Overlay.Present(Current with { History = null, SelectedHistory = null, Trial = null });
        foreach (var view in views) view.Present(Current);
    }

    public void Dispose()
    {
        if (disposed) return;
        shell.PropertyChanged -= Changed;
        ClearTurn();
        Publish(new());
        disposed = true;
        views.Clear();
    }

    private sealed class Command(Action<object?> execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => execute(parameter);
    }
}
