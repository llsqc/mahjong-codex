using System.Diagnostics;
using MahjongCodex.App.Demo;
using MahjongCodex.App.IntegratedDemo;
using MahjongCodex.Desktop.Comparison;
using MahjongCodex.Desktop.History;
using MahjongCodex.Desktop.MainPanel;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;

public static class HomeProbe
{
    // Run the 217 data path without App, HWND, dispatcher, or rendering.
    public static async Task<object> Run(bool first, string directory = "../scratch/demo-v1")
    {
        var times = new Dictionary<string,double>();
        var watch = Stopwatch.StartNew();
        var matches = await DemoLibrary.LoadAsync(directory, default);
        times["load"] = watch.Elapsed.TotalSeconds;
        var clock = new MonotonicClock(TimeProvider.System);
        using var c = new DemoController(matches, clock);
        times["controller"] = watch.Elapsed.TotalSeconds - times["load"];
        var panel = new PanelModel(new(), c.Commands);
        var history = new HistoryViewModel(c.Commands);
        int frames = 0, hands = 0, events = 0;
        var steps = new List<double>();
        var changes = new List<double>();
        var switches = new List<double>();
        DecisionKey? previous = null;
        if (matches.Length != 20) throw new InvalidDataException("match count");
        for (int m = 0; m < matches.Length; m++)
        {
            var match = matches[m];
            events += match.EventCount;
            for (int h = 0; h < match.Hands.Length; h++)
            {
                hands++;
                var turns = match.Hands[h].Turns;
                for (int i = 0; i < turns.Length; i++)
                {
                    var start = Stopwatch.GetTimestamp();
                    if (i > 0) c.Seek(i);
                    else if (h > 0) c.SelectHand(h);
                    else if (m > 0) c.SelectMatch(m);
                    var now = clock.Now;
                    var s = Preview.ForPanel(c.Current, now);
                    panel.Present(s);
                    var comparison = ComparisonModel.Create(s, now, c.Commands);
                    history.Present(c.Current);
                    var elapsed = Stopwatch.GetElapsedTime(start).TotalSeconds;
                    if (frames == 0) times["firstView"] = watch.Elapsed.TotalSeconds;
                    else (i > 0 ? steps : h > 0 ? changes : switches).Add(elapsed);

                    var expected = turns[i];
                    if (s.Turn is not { Primary: { Source: AdviceSource.Offline } p } t ||
                        t.Key == previous || p.Key != t.Key || !t.Allows(p.Action) ||
                        t.Akagi?.Key != t.Key || t.Codex?.Key != t.Key ||
                        !t.Key.DecisionId.StartsWith(match.Id + "/", StringComparison.Ordinal) ||
                        !s.IsPlayback || s.Live || s.Ready || s.Connected || s.Trial != null ||
                        s.Sequence != expected.Seq || history.Current?.Key != expected.Entry.Key ||
                        s.Position != expected.Entry.Position || !panel.ShowBoard ||
                        panel.DisplayTiles.Count != s.Position!.Hand.Length ||
                        comparison?.Key != t.Key || comparison.Focus?.Selection.Action.Id != p.Action.Id ||
                        !expected.Notes.Any(n => n.Kind == "decision" && n.Seq == expected.Seq &&
                            n.Codex == s.Demo!.CodexText && n.Akagi == s.Demo.AkagiText))
                        throw new InvalidDataException($"{match.Id}/{h}/{i} seq={expected.Seq}");
                    previous = t.Key;
                    if (frames++ == 0)
                    {
                        if (first) Console.WriteLine("ready");
                        watch.Restart();
                    }
                }
            }
        }
        times["remaining"] = watch.Elapsed.TotalSeconds;
        if (hands != 140 || frames != 1498 || steps.Count != 1358 || switches.Count != 19 || changes.Count != 120)
            throw new InvalidDataException("incomplete run");
        using var process = Process.GetCurrentProcess();
        static double[] Ms(List<double> data) => data.Select(t => Math.Round(t * 1000, 5)).ToArray();
        return new { times, peak = process.PeakWorkingSet64, frames, hands, events, matches = matches.Length,
            stepMs = Ms(steps), handMs = Ms(changes), matchMs = Ms(switches) };
    }
}
