using System.Collections.Concurrent;
using MahjongCodex.Akagi;
using MahjongCodex.Domain;

namespace MahjongCodex.Practice;

public sealed partial class Session
{
    readonly IWebTail? direct;
    readonly LocalWorker? worker;
    readonly ConcurrentDictionary<DecisionKey,ReplayContext> contexts = new();
    CancellationTokenSource? run;
    TableSnapshot? submitted;
    Task<BoundReference?>? pendingModel;
    public string ModelStatus { get; private set; } = "";

    public Session(IWebTail input,string executable,string format,IClock clock)
        : this(null,format,"",clock,true)
    {
        direct=input;
        worker=new LocalWorker(executable,clock,t=>t.Key!=null && contexts.TryGetValue(t.Key,out var c) ? c : null);
    }

    void RetireModel()
    {
        if (submitted?.Key is { } key) contexts.TryRemove(key,out _);
        run?.Cancel();
        run?.Dispose();
        submitted=null;
        pendingModel=null;
        run=null;
        ModelStatus="";
    }

    async Task PollDirect(CancellationToken token)
    {
        var batch=await direct!.PollAsync(clock.Now,token);
        foreach(var row in batch)
        {
            token.ThrowIfCancellationRequested();
            if (row.Kind!=RowKind.MjaiEvent || !row.Live) throw new InvalidDataException("unexpected_input");
            Apply(row);
            if (Flow.Completed) { Finished=true; break; }
        }
        if (!ReferenceEquals(submitted,Flow.Snapshot) || Recovering || Finished) RetireModel();
        if (Finished || Recovering || Flow.ModelWindow is not { } ctx || Flow.Snapshot is not { } turn) return;
        if (submitted==null)
        {
            submitted=turn;
            var prefix=ctx.Prefix;
            contexts[ctx.Key]=new(ctx.Key,prefix.Opening,
                [..prefix.Markers.Select(m=>new Marker(m.AfterEvents,m.Kind,m.Actor,m.Tile))]);
            run=CancellationTokenSource.CreateLinkedTokenSource(token);
            var cancel=run.Token;
            ModelStatus="本地 Akagi 分析中";
            pendingModel=Task.Run(async () =>
            {
                try { return await worker!.AnalyzeAsync(turn,cancel); }
                catch (Exception e) when (e is WorkerException or OperationCanceledException or ObjectDisposedException)
                { return null; }
            });
        }
        if (pendingModel is not { IsCompleted:true } ready) return;
        pendingModel=null;
        var result=await ready;
        token.ThrowIfCancellationRequested();
        if (result!=null && Flow.BindModel(turn,result))
        {
            Responses++;
            ModelStatus="";
            operations.Reference(Flow);
        }
        else ModelStatus="本巡无可核对的本地建议";
    }

    async ValueTask CloseDirect()
    {
        RetireModel();
        try { await worker!.DisposeAsync(); }
        finally { await direct!.DisposeAsync(); }
    }
}
