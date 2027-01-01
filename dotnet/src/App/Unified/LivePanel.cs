using System.Collections.Immutable;
using MahjongCodex.App.UI;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;

namespace MahjongCodex.Practice;

// Called on the UI thread. The background calculation only sees an immutable turn.
public sealed class LivePanel(System.Action<DisplaySnapshot> publish,IClock clock) : IDisposable
{
    TableSnapshot? observed;
    CancellationTokenSource? work;
    Task<ImmutableArray<CandidateEvidence>?>? evidence;
    DisplaySnapshot last=new();
    TimeSpan verified;
    object? previousAction;

    public bool Update(Session s,JointAnalysis? joint,bool force)
    {
        var flow=s.Flow;
        var view=s.Finished || s.Recovering || !flow.Active ? null : flow.Snapshot;
        if(view is not {Live:true,Sync:SyncStatus.Synchronized,State:{} state} || state.Hand.Contains(null))
            view=null;
        var key=view?.Key;
        bool current=key!=null && view!.IsCurrent(key,clock,default);
        if(observed!=view)
        {
            Dispose();
            observed=view;
            if(current)
            {
                work=new();
                var token=work.Token;
                var input=view!;
                evidence=Task.Run<ImmutableArray<CandidateEvidence>?>(()=>
                {
                    try { return TurnEvidence.Immediate(input,token); }
                    catch(Exception e) when(e is OperationCanceledException or ArgumentException or InvalidOperationException or ContractException)
                    { return null; }
                });
            }
        }
        DisplaySnapshot next=new();
        if(view!=null)
        {
            next=new() { Session=view.Session,Sequence=view.Sequence,Position=view.State,
                Connected=true,TargetConfirmed=true,Live=true,Focused=true,Sync=view.Sync };
            if(current && key!=null)
            {
                var bound=flow.CurrentReference;
                var move=flow.Suggestion;
                var valid=bound!=null && move!=null && view.Accepts(bound,clock,default);
                var answer=valid && joint?.Result is {} result && result.Key==key && result.Reference==bound
                    ? result : null;
                var primary=answer?.Action ?? (valid && joint?.Thinking!=true ? move : null);
                if(!Equals(previousAction,primary)) { verified=clock.Now; previousAction=primary; }
                Suggestion? local=valid ? new(key,move!,AdviceSource.Akagi,verified,"Akagi 模型参考",bound!.Source) : null;
                Suggestion? cloud=answer==null ? null : new(key,answer.Action,AdviceSource.Cloud,verified,answer.Reason,bound!.Source);
                var rows=evidence is {IsCompletedSuccessfully:true} ready ? ready.Result : null;
                next=next with {Turn=new(key,view.Deadline,view.Legal!,view.State!.EffectiveCount==14,
                    primary==null ? null : cloud??local,cloud,local,rows,ChoiceReason:answer?.Reason)};
            }
            next=next.At(clock.Now);
        }
        static DisplayTurn? Basic(DisplayTurn? turn)=>turn==null ? null : turn with {Candidates=null};
        // Checked() filters candidates into a fresh array, so compare the publication inputs separately.
        if(!force && (next with {Turn=null}) == (last with {Turn=null}) &&
            Basic(next.Turn)==Basic(last.Turn) &&
            (next.Turn?.Candidates!=null)==(last.Turn?.Candidates!=null)) return false;
        last=next;
        publish(next);
        return true;
    }

    public void Dispose()
    {
        work?.Cancel();
        work?.Dispose();
        work=null;
        evidence=null;
        previousAction=null;
    }
}
