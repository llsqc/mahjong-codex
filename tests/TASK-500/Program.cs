using System.IO;
using MahjongCodex.App;
using MahjongCodex.App.Batch23;
using MahjongCodex.App.Demo;
using MahjongCodex.App.IntegratedDemo;
using MahjongCodex.Domain;

internal static partial class Program
{
    private static string? recent;

    [STAThread]
    private static int Main(string[] args)
    {
        MatchBridge.Start = m => new Fake(m);
        MatchBridge.LastCompleted = _ => recent;
        if (args.Length == 0 && Directory.Exists(Path.Combine(AppContext.BaseDirectory, "demo-v1")))
        {
            // Same WPF application and timer. Only the bridge uses an in-process simulation.
            var app = new App();
            app.InitializeComponent();
            return app.Run();
        }
        if (args is not ["--check", var path]) return 2;
        var matches = DemoLibrary.LoadAsync(path, default).GetAwaiter().GetResult();
        var clock = new MonotonicClock(TimeProvider.System);
        try { CheckLayout(matches, clock); }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        MatchBridge.Start = m => new Fake(m);
        recent = null;
        using var ui = new DemoController(matches, clock);
        void Send(string action) => ui.Commands.DemoCommand!.Execute(action);
        void Check(bool ok, string why)
        {
            if (!ok) throw new InvalidOperationException(why);
        }
        void Masked()
        {
            var frame = Preview.ForPanel(ui.Current, clock.Now);
            Check(frame.Demo is { Settlement: null, FinalScores: null, ActualText: null, Mode: "self" } &&
                frame.History is { Length: 0 } && frame.SelectedHistory == null, "future data");
        }

        int reviews = 0, total = 0;
        ui.ReviewRequested += (_, _) => reviews++;
        for (int i = 0; i < matches.Length; i++)
        {
            var match = matches[i];
            ui.SelectMatch(i);
            var last = ui.Current.History!.Value[^1].Key;
            ui.Commands.SelectHistory!.Execute(last);
            Check(ui.Current.SelectedHistory == last, "original history");
            Send("call");
            Check(ui.Current.Demo?.Mode == "call", "exercise");
            Send("start");
            var first = ui.Current.Sequence;
            Check(first == match.Hands[0].Turns[0].Seq, "restart");
            Send("play");
            ui.Tick();
            Send("call");
            Send("recent");
            ui.SelectMatch((i + 1) % matches.Length);
            ui.SelectHand(1);
            ui.Seek(1);
            ui.Commands.SelectHistory.Execute(last);
            Masked();
            Check(ui.Current.Sequence == first && ui.Current.Turn == null && ui.Current.Demo?.Playing == false, "pause");
            Send("play");
            foreach (var hand in match.Hands)
            foreach (var turn in hand.Turns)
            {
                Masked();
                Check(ui.Current.Sequence == turn.Seq && ui.Current.Demo?.HandLabel == hand.Label &&
                    !ui.Current.Demo.MatchTitle.Contains(match.Title) && ui.Current.Demo.Playing && ui.Current.Position == turn.Entry.Position, "sequence");
                total++;
                if (turn.Seq == first) Send("next");
                else ui.Tick();
            }
            Check(recent == match.Id && ui.MatchNotice == "已结束，已保存" &&
                ui.Current.SelectedHistory == last && ui.Current.Demo?.FinalScores != null, "completion");
            Send("review");
            Check(reviews == i + 1 && ui.Current.Sequence == first, "review");
        }

        ui.SelectMatch(0);
        Send("recent");
        Check(reviews == matches.Length + 1 && ui.Current.Demo!.MatchTitle.Contains(matches[^1].Title), "recent");
        ui.SelectMatch(0);
        var fake = new Fake(matches[0]);
        MatchBridge.Start = _ => fake;
        Send("start");
        Send("stop");
        ui.Tick();
        Check(fake.Disposals == 1 && ui.Current.Turn == null && ui.Current.Position == null, "stop");
        MatchBridge.Start = m => new Fake(m, saved: false);
        Send("start");
        for (int i = 0; i < matches[0].Hands.Sum(h => h.Turns.Length); i++) ui.Tick();
        Check(ui.MatchNotice == "已结束，未保存" && recent == matches[^1].Id, "unsaved");
        foreach (var fault in new[] { "throw", "early", "repeat" })
        {
            fake = new Fake(matches[0], fault);
            MatchBridge.Start = _ => fake;
            Send("start");
            ui.Tick();
            Check(ui.Current.Turn == null && ui.Current.History is { Length: 0 } &&
                fake.Disposals == 1 && ui.MatchNotice.Contains("中断"), fault);
        }
        MatchBridge.Start = null;
        Send("start");
        Check(ui.Current.Turn == null && ui.MatchNotice.Contains("未就绪"), "missing");
        MatchBridge.LastCompleted = _ => "invalid";
        Send("recent");
        Check(ui.Current.Turn == null && reviews == matches.Length + 1, "invalid recent");
        MatchBridge.LastCompleted = _ => throw new IOException();
        Send("recent");
        Check(ui.MatchNotice.Contains("读取失败"), "read error");
        Send("self");
        ui.Seek(0);
        Check(ui.Current.History is { Length: > 0 }, "demo recovery");
        fake = new Fake(matches[0]);
        MatchBridge.Start = _ => fake;
        Send("start");
        ui.Dispose();
        ui.Tick();
        Check(fake.Disposals == 1, "close");
        Console.WriteLine($"PASS {matches.Length} matches, {total} decisions, {reviews} reviews, lifecycle and faults");
        return 0;
    }

    private sealed class Fake(DemoMatch match, string fault = "", bool saved = true) : IMatchRun
    {
        private int h, t, calls;
        public int Disposals { get; private set; }
        public bool Saved { get; private set; }
        public bool Next(out int hand, out int turn)
        {
            hand = h;
            turn = t;
            if (++calls == 2)
            {
                if (fault == "throw") throw new IOException();
                if (fault == "early") return false;
                if (fault == "repeat") { hand = turn = 0; return true; }
            }
            if (h == match.Hands.Length)
            {
                if (saved) recent = match.Id;
                Saved = saved;
                return false;
            }
            if (++t == match.Hands[h].Turns.Length) { h++; t = 0; }
            return true;
        }
        public void Dispose() => Disposals++;
    }
}
