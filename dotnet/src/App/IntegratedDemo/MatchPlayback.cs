using System.Collections.Immutable;
using MahjongCodex.App.Batch23;
using MahjongCodex.App.Demo;

namespace MahjongCodex.App.IntegratedDemo;

public sealed partial class DemoController
{
    private readonly ImmutableArray<DemoMatch> matches;
    private IMatchRun? run;
    private bool paused;
    private bool completed;
    private int expectedHand;
    private int expectedTurn;

    public event EventHandler? ReviewRequested;
    public string MatchNotice { get; private set; } = "";
    internal bool InMatch => run != null;
    internal bool CanReview => completed;

    private bool HandleMatch(object? parameter)
    {
        if (run != null)
        {
            switch (parameter)
            {
                case "home" or "overlay": return false;
                case "play":
                    paused = !paused;
                    Render();
                    break;
                case "next": Advance(); break;
                case "stop": Cancel("已停止，未保存"); break;
            }
            return true;
        }

        switch (parameter)
        {
            case "start":
                PauseDemo();
                completed = paused = false;
                expectedHand = expectedTurn = 0;
                MatchNotice = "";
                try { run = MatchBridge.Start?.Invoke(Player.Match); }
                catch (Exception) { Cancel("整场启动失败"); return true; }
                if (run == null) Cancel("整场服务未就绪");
                else Advance();
                return true;
            case "recent":
                PauseDemo();
                string? id;
                try { id = MatchBridge.LastCompleted?.Invoke(matches); }
                catch (Exception) { Cancel("最近对局读取失败"); return true; }
                var match = matches.FirstOrDefault(m => m.Id == id);
                if (match == null) Cancel("暂无可复盘的最近对局");
                else OpenReview(matches.IndexOf(match));
                return true;
            case "review":
                if (completed) OpenReview(Player.MatchIndex);
                return true;
            default: return false;
        }
    }

    private void PauseDemo()
    {
        selecting = true;
        try { Player.Pause(); }
        finally { selecting = false; }
    }

    private void OpenReview(int match)
    {
        selecting = true;
        try
        {
            Player.SelectMatch(match);
            Player.SelectHand(0);
            Player.Seek(0);
        }
        finally { selecting = false; }
        Refresh();
        ReviewRequested?.Invoke(this, EventArgs.Empty);
    }

    private void Advance()
    {
        if (run == null) return;
        try
        {
            if (!run.Next(out var hand, out var turn))
            {
                if (expectedHand != Player.Match.Hands.Length)
                    throw new InvalidOperationException();
                var saved = run.Saved;
                ReleaseRun();
                completed = true;
                MatchNotice = saved ? "已结束，已保存" : "已结束，未保存";
                Render();
                return;
            }
            if (hand != expectedHand || turn != expectedTurn || hand >= Player.Match.Hands.Length)
                throw new InvalidOperationException();

            // Both operations can publish. Never expose the intermediate hand or its full history.
            selecting = true;
            try
            {
                Player.SelectHand(hand);
                Player.Seek(turn);
            }
            finally { selecting = false; }
            if (++expectedTurn == Player.Hand.Turns.Length)
            {
                expectedHand++;
                expectedTurn = 0;
            }
            mode = "self";
            Render();
        }
        catch (Exception) { Cancel("整场中断，请重新开始"); }
    }

    private void ReleaseRun()
    {
        var previous = run;
        run = null;
        try { previous?.Dispose(); }
        catch (Exception) { /* Cleanup must not prevent revoking the displayed decision. */ }
    }

    private void Cancel(string notice)
    {
        ReleaseRun();
        completed = false;
        mode = "self";
        MatchNotice = notice;
        Publish(new()
        {
            Demo = new(Player.MatchLabels[Player.MatchIndex], Player.Hand.Label, Player.TurnIndex + 1,
                null, null, false, mode),
            History = [], Preferences = Current.Preferences, Status = notice
        });
    }
}
