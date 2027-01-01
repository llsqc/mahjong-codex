using System.Collections.Immutable;
using MahjongCodex.Codex;
using MahjongCodex.Codex.Transport;
using MahjongCodex.Decision;
using MahjongCodex.Domain;
using MahjongCodex.GameState;
using MahjongCodex.Scoring;
using MahjongCodex.WebFlow;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.Practice;

// Only the owner thread calls Tick. The worker sees immutable snapshots and cannot publish.
public sealed class JointAnalysis(ICodexClient client, IClock clock) : IDisposable
{
    sealed class PracticeRules(DecisionContext context) : IRules
    {
        readonly Rules rules = new();
        public LegalActions Enumerate(State s, ActionWindow w, ImmutableArray<Event> prefix) =>
            rules.DerivePractice(s,w,context.Passed,prefix).Result.Legal;
        public Score? Evaluate(State s, Action action, ImmutableArray<Event> prefix) =>
            rules.Evaluate(s,action,prefix);
    }

    public static JointAnalysis Connect(IClock clock)
    {
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OpenAI","Codex","bin");
        if (!Directory.Exists(root)) throw new IOException("codex_missing");
        var exe = new DirectoryInfo(root).EnumerateDirectories()
            .Where(d => !d.Attributes.HasFlag(FileAttributes.ReparsePoint) && d.Name.All(char.IsAsciiHexDigit))
            .Select(d => new FileInfo(Path.Combine(d.FullName,"codex.exe")))
            .Where(f => f.Exists && !f.Attributes.HasFlag(FileAttributes.ReparsePoint))
            .OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault() ?? throw new IOException("codex_missing");
        var work = Directory.CreateTempSubdirectory("mahjong-");
        var real = Subscription.Create(new(exe.FullName,work.FullName),clock,Scheduler.DeadlineFor,true);
        return new(real,clock) { owned=real, directory=work };
    }

    DecisionClient? owned;
    DirectoryInfo? directory;
    readonly CancellationTokenSource lifetime = new();
    readonly HashSet<DecisionKey> submitted = [];
    readonly SemaphoreSlim serial = new(1,1);
    Task<Advice?>? pending;
    TableSnapshot? active;
    CancellationTokenSource? current;
    public Advice? Result { get; private set; }
    public string Status { get; private set; } = "等待本巡 Akagi 参考";
    public bool Thinking => pending != null;
    public bool Paused { get; private set; }
    public int Requests => submitted.Count;
    public bool Sent => owned?.TurnSent == true;
    public string? Failure => owned?.FailureCode;

    public async Task WarmAsync(CancellationToken token)
    {
        if (owned == null) return;
        Status = "Codex 正在检查订阅和工具隔离";
        await Task.Run(async () => await owned.WarmupAsync(clock.Now + TimeSpan.FromSeconds(45),token),token);
        Status = "Codex 已就绪 · 等待本巡 Akagi 参考";
    }

    async Task<Advice?> Analyze(TableSnapshot turn, BoundReference reference, DecisionContext context,
        CancellationToken token)
    {
        await serial.WaitAsync(token);
        try
        {
            if (!turn.Accepts(reference,clock,token)) return null;
            using var scheduler = new Scheduler(turn.Session,clock,TimeProvider.System,client,
                rules:new PracticeRules(context), classify:e => e is CodexFailure f ? f.Kind : AdapterFailure.Unavailable);
            return await scheduler.DecideAsync(turn,reference,
                new Opportunity(context.Window,turn.Deadline-TimeSpan.FromSeconds(5),Context:context),token);
        }
        finally { serial.Release(); }
    }

    public void Tick(Session session)
    {
        if (Paused) return;
        var flow=session.Flow;
        var turn=flow.Snapshot;
        if (session.Finished || session.Recovering || turn?.Key == null ||
            flow.CurrentReference is not { } reference || flow.CurrentDecision is not { } context ||
            context.Key != turn.Key || !turn.Accepts(reference,clock,lifetime.Token))
        {
            Clear();
            return;
        }
        if (!ReferenceEquals(turn,active))
        {
            Clear();
            if (!submitted.Add(turn.Key)) return;
            active=turn;
            current=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            var token=current.Token;
            Status="Codex 分析中";
            pending=Task.Run(async () =>
            {
                try { return await Analyze(turn,reference,context,token); }
                catch (Exception) { return null; }
            });
        }
        if (pending is not { IsCompletedSuccessfully:true } done) return;
        pending=null;
        var answer=done.Result;
        if (answer is { Source:AdviceSource.Cloud } && answer.Key==turn.Key && answer.Reference==reference &&
            clock.Now < turn.Deadline-TimeSpan.FromMilliseconds(500) &&
            turn.Accepts(reference,clock,lifetime.Token) && turn.Legal!.Actions.Contains(answer.Action))
        {
            Result=answer;
            Status=$"Codex · {answer.Reason}    Akagi 参考 · {PracticeText.Advice(flow.Suggestion)}";
        }
        else
        {
            Paused=Failure is "quota_exhausted" or "unknown_quota" or "requires_chatgpt_pro" or "account_changed"
                or "unsafe_thread" or "model_unavailable" or "mcp_enabled" or "server_request_denied"
                or "unexpected_item" or "usageLimitExceeded";
            Status=Paused ? $"本场 Codex 暂停（{Failure}）· 仅显示 Akagi" :
                answer?.FallbackReason=="timeout" || clock.Now >= turn.Deadline-TimeSpan.FromMilliseconds(500) ? "Codex 超时 · 仅显示 Akagi" : "Codex 未返回有效建议 · 仅显示 Akagi";
        }
    }

    void Clear()
    {
        if (active == null) return;
        try { current!.Cancel(); }
        catch (AggregateException) { /* A faulty adapter cannot keep a stale suggestion alive. */ }
        current!.Dispose();
        current=null;
        pending=null;
        active=null;
        Result=null;
        Status="等待本巡 Akagi 参考";
    }

    public void Dispose()
    {
        Clear();
        lifetime.Cancel();
        owned?.Dispose();
        lifetime.Dispose();
        try { directory?.Delete(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
