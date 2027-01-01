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
public sealed class JointAnalysis : IDisposable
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
        var a = Directory.CreateTempSubdirectory("mahjong-");
        try
        {
            var b = Directory.CreateTempSubdirectory("mahjong-");
            try { return new(clock, new Lane(exe.FullName,a,clock), new Lane(exe.FullName,b,clock)); }
            catch { b.Delete(); throw; }
        }
        catch { a.Delete(); throw; }
    }

    // A DecisionClient allows only one outstanding operation. Never reuse an interrupted
    // client: cancellation can outlive the task that was waiting on a pipe.
    sealed class Lane : IDisposable
    {
        readonly Func<DecisionClient>? create;
        readonly DirectoryInfo? directory;
        public ICodexClient Client { get; private set; }
        public DecisionClient? Real => create == null ? null : (DecisionClient)Client;

        public Lane(ICodexClient client) => Client=client;
        public Lane(string exe,DirectoryInfo work,IClock clock)
        {
            directory=work;
            create=()=>Subscription.Create(new(exe,work.FullName),clock,Scheduler.DeadlineFor,true);
            Client=create();
        }
        public void Interrupt()
        {
            if(create==null) return;
            Real!.Dispose();
            Client=create();
        }
        public void Dispose()
        {
            Real?.Dispose();
            try { directory?.Delete(); }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException) { }
        }
    }

    sealed class Job(TableSnapshot turn,BoundReference reference,Lane lane,int plays)
    {
        public readonly TableSnapshot Turn=turn;
        public readonly BoundReference Reference=reference;
        public readonly int Plays=plays;
        public readonly Lane Lane=lane;
        public readonly CancellationTokenSource Stop=new();
        public Task<Advice?>? Pending;
        public Advice? Answer;
        public string? Error;

        public void Retire()
        {
            if(Pending!=null)
            {
                try { Stop.Cancel(); }
                catch(AggregateException) { }
                Lane.Interrupt();
            }
            Stop.Dispose();
        }
    }

    readonly IClock clock;
    readonly Lane[] lanes;
    readonly HashSet<DecisionKey> submitted=[];
    Job? current, previous;
    Session? owner;
    int recoveries, hands;
    bool disposed;
    public JointAnalysis(ICodexClient client,IClock clock) : this(client,client,clock) { }
    public JointAnalysis(ICodexClient first,ICodexClient second,IClock clock) :
        this(clock,new Lane(first),new Lane(second)) { }
    JointAnalysis(IClock clock,Lane first,Lane second)
    {
        this.clock=clock;
        lanes=[first,second];
    }

    // Only Result can be used for live play. Review answers are never rebound to a later turn.
    public Advice? Result { get; private set; }
    public Advice? CurrentAnswer => current?.Answer;
    public Advice? PreviousResult => previous?.Answer;
    public bool PreviousThinking => previous?.Pending!=null;
    public string? PreviousFailure => PreviousThinking ? null : previous?.Error;
    public string Status { get; private set; }="等待本巡 Akagi 参考";
    public bool Thinking => current?.Pending!=null;
    public bool Paused { get; private set; }
    public int Requests => submitted.Count;
    public bool Sent => lanes.Any(l=>l.Real?.TurnSent==true);
    public string? Failure { get; private set; }

    public async Task WarmAsync(CancellationToken token)
    {
        var clients=lanes.Select(l=>l.Client).OfType<DecisionClient>().Distinct().ToArray();
        if(clients.Length==0) return;
        Status="Codex 正在检查订阅和工具隔离";
        var deadline=clock.Now+TimeSpan.FromSeconds(45);
        // Task.Run would wrap ValueTask in Task<ValueTask> and report ready while still busy.
        await Task.WhenAll(clients.Select(c=>Task.Run(async ()=>await c.WarmupAsync(deadline,token),token)));
        Status="Codex 已就绪 · 等待本巡 Akagi 参考";
    }

    static string FailureTag(string code) => code switch
    {
        "quota_exhausted" or "unknown_quota" or "requires_chatgpt_pro" or "account_changed"
        or "unsafe_thread" or "model_unavailable" or "mcp_enabled" or "server_request_denied"
        or "unexpected_item" or "usageLimitExceeded" or "serverOverloaded" or "httpConnectionFailed"
        or "responseStreamConnectionFailed" or "internalServerError" or "unauthorized" or "badRequest"
        or "sandboxError" or "responseStreamDisconnected" or "responseTooManyFailedAttempts"
        or "disconnected" or "invalid_rpc" or "rpc_rejected" or "turn_failed" or "missing_answer"
        or "invalid_answer" or "busy" or "cancelled" or "duplicate_or_stale" or "invalid_request"
        or "timeout" or "transport_error" or "launch_denied" => code,
        _ => "adapter_failure"
    };

    async Task<Advice?> Analyze(Job job,DecisionContext context,ICodexClient client,CancellationToken token)
    {
        try
        {
            using var scheduler=new Scheduler(job.Turn.Session,clock,TimeProvider.System,client,
                rules:new PracticeRules(context),classify:e=>
                {
                    if(e is CodexFailure failure)
                    {
                        job.Error=FailureTag(failure.Code);
                        return failure.Kind;
                    }
                    job.Error=e is IOException ? "transport_error" : "adapter_failure";
                    return AdapterFailure.Unavailable;
                });
            return await scheduler.AnalyzePracticeAsync(job.Turn,job.Reference,context,token);
        }
        catch(Exception) { job.Error="analysis_failed"; return null; }
    }

    void Complete(Job? job)
    {
        if(job?.Pending is not { IsCompletedSuccessfully:true } done) return;
        job.Pending=null;
        if(done.Result is { Source:AdviceSource.Cloud } answer && answer.Key==job.Turn.Key &&
            answer.Reference==job.Reference && job.Turn.Legal!.Actions.Contains(answer.Action))
        {
            job.Answer=answer;
            return;
        }
        var code=job.Error ?? done.Result?.FallbackReason ?? "decision_rejected";
        job.Error=code;
        if(code is "quota_exhausted" or "unknown_quota" or "requires_chatgpt_pro" or "account_changed"
            or "unsafe_thread" or "model_unavailable" or "mcp_enabled" or "server_request_denied"
            or "unexpected_item" or "usageLimitExceeded" or "unauthorized")
        {
            Failure=code;
            Paused=true;
        }
    }

    public void Tick(Session session)
    {
        if(disposed) return;
        Result=null;
        // A terminal access failure must still pause the session if that job's
        // discard boundary arrived on the same tick as its completion.
        Complete(previous);
        Complete(current);
        if(Paused)
        {
            Clear();
            Status=$"本场 Codex 暂停（{Failure}）· 仅显示 Akagi";
            return;
        }
        var flow=session.Flow;
        var turn=flow.Snapshot;
        var reset=session.Finished || session.Recovering || !flow.Active ||
            turn is not { Sync:SyncStatus.Synchronized, Live:true, State:not null };
        if(reset || owner!=session || hands!=flow.Hands || recoveries!=session.Recoveries)
        {
            Clear();
            owner=session;
            hands=flow.Hands;
            recoveries=session.Recoveries;
        }
        if(reset || turn==null) return;

        // A single Poll can include multiple discards. Compare absolute counters, not ticks.
        int count=flow.Plays.Count;
        if(previous!=null && previous.Plays+1!=count)
        {
            previous.Retire();
            previous=null;
        }
        if(current!=null && current.Plays!=count)
        {
            if(current.Plays+1==count) previous=current;
            else current.Retire();
            current=null;
        }
        if(turn is {Key:{} key,Legal.Actions.Length:>1} && current?.Turn.Key!=key)
        {
            current?.Retire();
            current=null;
            if(flow.CurrentReference is {} reference && flow.CurrentDecision is {} context &&
                context.Key==key && turn.Accepts(reference,clock,default) && submitted.Add(key))
            {
                var lane=lanes[count%2];
                var job=current=new(turn,reference,lane,count);
                var client=lane.Client;
                var token=job.Stop.Token;
                job.Pending=Task.Run(()=>Analyze(job,context,client,token));
            }
        }
        Failure=Thinking ? null : current?.Error;
        if(current?.Answer is {} valid && current.Turn==turn && flow.CurrentReference==current.Reference &&
            turn.Accepts(current.Reference,clock,default))
            Result=valid;
        Status=Result!=null ? $"Codex · {Result.Reason}    Akagi 参考 · {PracticeText.Advice(flow.Suggestion)}" :
            Thinking ? "Codex 分析中" :
            current?.Answer!=null ? "本巡分析已返回 · 仅供回看" :
            current!=null ? $"Codex 未返回有效建议（{Failure}）· 仅显示 Akagi" :
            PreviousThinking ? "上一巡 Codex 分析中" : "等待本巡 Akagi 参考";
    }

    void Clear()
    {
        previous?.Retire();
        previous=null;
        current?.Retire();
        current=null;
        Result=null;
        if(!Paused) Status="等待本巡 Akagi 参考";
    }

    public void Dispose()
    {
        if(disposed) return;
        disposed=true;
        Clear();
        foreach(var lane in lanes) lane.Dispose();
    }
}
