using System.Diagnostics;
using System.Text.Json;
using MahjongCodex.App.Demo;
using MahjongCodex.App.UI;
using MahjongCodex.Desktop;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using MahjongCodex.Scoring;
using MahjongCodex.Strategy;
using MahjongCodex.Tiles;
using MahjongCodex.WebFlow;

if (args[0] == "home")
{
    for (int i = 0; i <= int.Parse(args[1]); i++)
        Console.WriteLine(JsonSerializer.Serialize(await HomeProbe.Run(i == 0)));
    return;
}
if (args[0] == "demo")
{
    for (int i = 0; i <= int.Parse(args[1]); i++)
    {
        var stats = new Dictionary<string, double>();
        int count = await Probe.Demo(stats);
        if (count != 1498) throw new InvalidOperationException("turn count");
        Console.WriteLine(JsonSerializer.Serialize(new { times = stats, frames = count,
            peak = Process.GetCurrentProcess().PeakWorkingSet64 }));
    }
    return;
}
var folder = Path.GetFullPath(args[0]);
if (Path.GetDirectoryName(folder) != Path.GetFullPath("../scratch/097/logs"))
    throw new ArgumentException("scratch only");
var inputs = JsonElement.Parse(File.ReadAllBytes(Path.Combine(folder, "input.json")));
var path = Path.Combine(folder, "inspector.jsonl");
var collected = new List<(Dictionary<string, double> Times, object Chain, object Local,
    TableSnapshot Turn, Advice Advice, long Peak)>();
for (int n = 0; n <= int.Parse(args[1]); n++)
{
    var sample = inputs[(n + int.Parse(args[2])) % 2];
    var times = new Dictionary<string, double>();
    var (chain, turn, advice) = await Probe.Web(path, sample, times);
    if (n == 0) Console.WriteLine("ready");
    File.Delete(path);
    var local = await Probe.Local(sample, times);
    using var process = Process.GetCurrentProcess();
    collected.Add((times, chain, local, turn, advice, process.PeakWorkingSet64));
}
// Keep view-model initialization and its background candidate work out of the paired measurements.
foreach (var (times, chain, local, turn, advice, peak) in collected)
{
    foreach (var source in new[] { TableSourceKind.AkagiLog, TableSourceKind.SteamVision })
    {
        var watch = Stopwatch.StartNew();
        Probe.Display(folder, source, turn, advice);
        times[source.ToString()] = watch.Elapsed.TotalSeconds;
    }
    Console.WriteLine(JsonSerializer.Serialize(new { times, chain, local, peak }));
}

public static class Probe
{
    sealed class Mock(Stopwatch watch) : ICodexClient
    {
        public double Enter, Leave;
        public Request? Request;
        public ValueTask<Answer> AskAsync(Request request, CancellationToken token)
        {
            Enter = watch.Elapsed.TotalSeconds;
            if (Request != null) throw new InvalidOperationException("duplicate");
            Request = request;
            var answer = Answer.FromJson(JsonSerializer.Serialize(new {
                decision_id = request.DecisionId, action_id = "a2",
                fact_ids = new[] { "ukeire.a2" }, reason = "synthetic" }));
            Leave = watch.Elapsed.TotalSeconds;
            return new(answer);
        }
    }

    public static async Task<(object, TableSnapshot, Advice)> Web(string path, JsonElement data,
        Dictionary<string, double> times)
    {
        var rows = data.GetProperty("rows").Deserialize<string[]>()!;
        using (var output = new StreamWriter(new FileStream(path, FileMode.CreateNew)))
            output.Write(rows[0] + rows[1]);
        var watch = new Stopwatch();
        var mock = new Mock(watch);
        var clock = new ManualClock(TimeSpan.FromSeconds(10));
        await using var flow = new Flow(path, new(TableSourceKind.AkagiLog, 1),
            data.GetProperty("format").GetString()!, clock, TimeProvider.System, mock);
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        watch.Start();
        File.AppendAllText(path, rows[2]);
        if (await flow.PollAsync(stop.Token) != null) throw new InvalidOperationException("early");
        double draw = watch.Elapsed.TotalSeconds;
        File.AppendAllText(path, rows[3]);
        Advice? a;
        while ((a = await flow.PollAsync(stop.Token)) == null)
            await Task.Delay(1, stop.Token);
        double end = watch.Elapsed.TotalSeconds;
        var snapshot = flow.Snapshot!;
        if (a.Source != AdviceSource.Cloud || a.Reference?.Source != ReferenceSource.BotReaction ||
            await flow.PollAsync(stop.Token) != null) throw new InvalidOperationException("delivery");
        times["flow"] = end;
        times["draw"] = draw;
        times["decision"] = mock.Enter - draw;
        times["mock"] = mock.Leave - mock.Enter;
        times["finish"] = end - mock.Leave;
        return (new { id = a.Key.DecisionId, action = a.Action.Id, source = "cloud",
            request = mock.Request!.Json }, snapshot, a);
    }

    public static async Task<object> Local(JsonElement data, Dictionary<string, double> times)
    {
        var state = State.FromJson(data.GetProperty("actual").GetRawText());
        var before = State.FromJson(data.GetProperty("before").GetRawText());
        var window = new ActionWindow("draw", null, null, [..data.GetProperty("buttons").Deserialize<string[]>()!]);
        var rules = new Rules(new("synthetic", "strict", "off"));
        var math = new TileMath();
        var watch = Stopwatch.StartNew();
        var legal = rules.Enumerate(state, window, []);
        var shape = math.Calculate(state);
        var values = math.ForDiscards(state, legal.Actions);
        var facts = Defense.Facts(state, legal.Actions, []);
        times["local"] = watch.Elapsed.TotalSeconds;
        await using var cache = new DrawCache(rules, new ManualClock());
        watch.Restart();
        if (!await cache.Start(1, before, [], TimeSpan.FromSeconds(10)))
            throw new InvalidOperationException("build");
        times["build"] = watch.Elapsed.TotalSeconds;
        watch.Restart();
        var hit = cache.Lookup(1, state, window);
        times["hit"] = times["complete"] = watch.Elapsed.TotalSeconds;
        if (!legal.Complete || hit == null || !hit.Legal.Complete || hit.Shanten != shape ||
            !hit.Legal.Actions.Select(a => a.ToJson()).SequenceEqual(legal.Actions.Select(a => a.ToJson())) ||
            hit.Facts.Count != facts.Count || facts.Any(p => !JsonElement.DeepEquals(hit.Facts[p.Key].Json, p.Value.Json)) ||
            hit.Ukeire.Count != values.Count || values.Any(p => hit.Ukeire[p.Key].Shanten != p.Value.Shanten ||
                !hit.Ukeire[p.Key].Improvements.SequenceEqual(p.Value.Improvements)))
            throw new InvalidOperationException("cache mismatch");
        return new { actions = legal.Actions.Select(a => a.Json), shanten = shape.Minimum,
            facts = facts.ToDictionary(p => p.Key, p => p.Value.Json),
            ukeire = values.ToDictionary(p => p.Key, p => new object[] { p.Value.Shanten.Minimum,
                p.Value.Improvements.Select(x => new object[] { x.Tile.Code, x.Unseen }) }) };
    }

    public static void Display(string folder, TableSourceKind source, TableSnapshot turn, Advice advice)
    {
        var clock = new ManualClock(TimeSpan.FromSeconds(10));
        var queue = new Queue<System.Action>();
        using var shell = new ShellViewModel(clock, queue.Enqueue);
        using var ui = new DesktopSession(shell, clock, Path.Combine(folder, "empty.json"), () => Task.CompletedTask);
        shell.Bind(new(source, 1));
        shell.SetPresentation(true);
        var t = new TableSnapshot(shell.Session!, turn.Sequence, turn.Sync, turn.Live, turn.State,
            turn.Prefix, true, turn.Key!.DecisionId, turn.Legal, turn.Deadline);
        var port = ui.Begin(t, clock.Now, default);
        var reference = new BoundReference(t.Key!, source == TableSourceKind.AkagiLog ?
            ReferenceSource.BotReaction : ReferenceSource.LocalWorker, advice.Reference!.Value);
        ui.Deliver(port, advice with { Key = t.Key!, Reference = reference });
        while (queue.TryDequeue(out var callback)) callback();
        if (ui.Current.Turn?.Primary?.Action.Id != "a2" || !ui.Current.Turn.HasDisagreement(clock.Now))
            throw new InvalidOperationException("presentation");
        ui.Commands.SelectTrial!.Execute(new TrialSelection(t.Key!, t.Legal!.Actions[0]));
        if (ui.Current.Trial == null || ui.Current.Turn.Primary.Action.Id != "a2")
            throw new InvalidOperationException("trial");
        clock.AdvanceTo(t.Deadline);
        ui.Tick();
        if (ui.Current.Position != null || ui.Current.Turn != null || ui.Overlay.Panel != null)
            throw new InvalidOperationException("expiry");
    }

    sealed class NoTimer : IPlaybackTimer
    {
        public event EventHandler Tick { add { } remove { } }
        public void Start() => throw new InvalidOperationException();
        public void Stop() { }
    }

    public static async Task<int> Demo(Dictionary<string, double> times, string directory = "../scratch/demo-v1")
    {
        var watch = Stopwatch.StartNew();
        var matches = await DemoLibrary.LoadAsync(directory, default);
        times["load"] = watch.Elapsed.TotalSeconds;
        watch.Restart();
        using var player = new DemoPlayer(matches, new NoTimer());
        if (matches.Length != 20 || matches.Sum(m => m.Hands.Length) != 140)
            throw new InvalidOperationException("demo count");
        int frames = 0;
        for (int m = 0; m < matches.Length; m++)
        {
            player.SelectMatch(m);
            for (int h = 0; h < matches[m].Hands.Length; h++)
            {
                player.SelectHand(h);
                var turns = matches[m].Hands[h].Turns;
                for (int i = 0; i < turns.Length; i++)
                {
                    player.Seek(i);
                    if (player.Turn != turns[i] || string.IsNullOrEmpty(player.Frame.Progress))
                        throw new InvalidOperationException("seek");
                    frames++;
                }
            }
        }
        times["seek"] = watch.Elapsed.TotalSeconds;
        return frames;
    }
}
