using System.ComponentModel;
using System.Text.Json;
using MahjongCodex.Domain;

namespace MahjongCodex.Desktop;

// Host events run on the UI thread. Only the per-turn port crosses threads.
public sealed class ShellViewModel(IClock clock, Action<System.Action> post) : INotifyPropertyChanged, IDisposable
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public TableSession? Session { get; private set; }
    public SyncStatus Sync { get; private set; }
    public bool Focused { get; private set; }
    public bool Paused { get; private set; }
    public bool Hidden { get; private set; }
    public bool Closed { get; private set; }
    public AdvicePanel? Panel { get; private set; }
    public string Status => Session == null ? "未绑定" :
        (Session.Source == TableSourceKind.AkagiLog ? "Akagi 日志" : "Steam 视觉") + " · " +
        (Sync switch { SyncStatus.Synchronized => "已同步", SyncStatus.Waiting => "等待同步", _ => "失同步" });

    private readonly CancellationTokenSource lifetime = new();
    public CancellationToken Lifetime => lifetime.Token;
    internal IClock Clock => clock;
    public bool HasTurn => current != null;
    private long sequence = -1;
    private readonly Dictionary<TableSourceKind, long> generations = [];
    private readonly HashSet<string> displayed = new(StringComparer.Ordinal);
    private Turn? current;

    public void Bind(TableSession session)
    {
        ObjectDisposedException.ThrowIf(Closed, this);
        if (session.Generation <= generations.GetValueOrDefault(session.Source)) throw new ArgumentException("stale_session");
        generations[session.Source] = session.Generation;
        displayed.Clear();
        Session = session;
        sequence = -1;
        Sync = SyncStatus.Waiting;
        Focused = false;
        Clear();
    }

    public void Unbind()
    {
        Session = null;
        displayed.Clear();
        Sync = SyncStatus.Waiting;
        Focused = false;
        Clear();
    }

    public void SetPresentation(bool focused, bool paused = false, bool hidden = false)
    {
        if (Closed) return;
        Focused = focused && Session != null;
        Paused = paused;
        Hidden = hidden;
        if (!Focused || Paused || Hidden) Clear();
        else Notify();
    }

    public IAdviceView? Begin(TableSnapshot snapshot, CancellationToken cancellation = default)
    {
        if (Closed || snapshot.Session != Session || snapshot.Sequence <= sequence) return null;
        sequence = snapshot.Sequence;
        Sync = snapshot.Sync;
        Clear();
        if (!Focused || Paused || Hidden || snapshot.Key == null ||
            displayed.Contains(snapshot.Key.DecisionId) || !snapshot.IsCurrent(snapshot.Key, clock, cancellation)) return null;
        var turn = new Turn(this, snapshot, post);
        current = turn;
        turn.Register(cancellation);
        Notify();
        return turn;
    }

    public void Expire()
    {
        if (current is { } turn && !turn.Valid(clock)) Clear();
    }

    public void Clear()
    {
        var old = current;
        current = null;
        Panel = null;
        old?.Dispose();
        Notify();
    }

    private void Notify() => PropertyChanged?.Invoke(this, new(null));

    private void Render(Turn turn, Advice result)
    {
        if (turn != current) return;
        Expire();
        if (current == null || Panel != null) return;
        var snapshot = turn.Snapshot;
        if (result.Key != snapshot.Key || !Enum.IsDefined(result.Source) ||
            result.Elapsed < TimeSpan.Zero || string.IsNullOrWhiteSpace(result.Reason) ||
            !snapshot.Legal!.Actions.Any(a => JsonElement.DeepEquals(a.Json, result.Action.Json))) return;
        if (result.Reference is { } reference && !snapshot.Accepts(reference, clock, turn.Token)) return;
        if (result.Source != AdviceSource.Offline && result.Reference == null) return;
        if (result.Source == AdviceSource.Akagi && result.Reference!.Value.ActionId != result.Action.Id) return;
        var panel = AdvicePanel.Create(Status, snapshot.State!, result);
        if (!turn.Valid(clock)) { Clear(); return; }
        displayed.Add(result.Key.DecisionId);
        Panel = panel;
        Notify();
    }

    public void Dispose()
    {
        if (Closed) return;
        Closed = true;
        try { Unbind(); }
        finally
        {
            try { lifetime.Cancel(); }
            finally { lifetime.Dispose(); }
        }
    }

    private sealed class Turn(ShellViewModel owner, TableSnapshot snapshot, Action<System.Action> dispatch)
        : IAdviceView, IDisposable
    {
        public TableSnapshot Snapshot => snapshot;
        public CancellationToken Token { get; private set; }
        private CancellationTokenRegistration registration;
        private volatile bool disposed;
        public void Register(CancellationToken token)
        {
            Token = token;
            registration = token.Register(Clear);
        }
        public bool Valid(IClock time) => snapshot.IsCurrent(snapshot.Key!, time, Token);
        public void Show(Advice advice)
        {
            if (!disposed) dispatch(() => owner.Render(this, advice));
        }
        public void Clear()
        {
            if (!disposed) dispatch(() => { if (owner.current == this) owner.Clear(); });
        }
        public void Dispose()
        {
            disposed = true;
            registration.Unregister();
        }
    }
}
