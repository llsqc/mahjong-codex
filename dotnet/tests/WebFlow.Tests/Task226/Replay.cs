using System.Collections.Concurrent;
using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Scoring;
using Xunit;

namespace MahjongCodex.WebFlow.Tests.Task226;

public sealed partial class Replay
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../.."));
    private static JsonElement Read(string file) => JsonElement.Parse(File.ReadAllText(Path.Combine(Root, "tests", file)));
    private static string Line(object item) => JsonSerializer.Serialize(item) + "\n";

    private sealed class Log : IClock, ICodexClient, IAsyncDisposable
    {
        public TimeSpan Now { get; set; } = TimeSpan.FromSeconds(1);
        public readonly Flow Flow;
        public readonly string FileName;
        public readonly ConcurrentQueue<string> Calls = new();
        public readonly List<string> Shown = [];
        public TaskCompletionSource<Answer>? Hold;
        public readonly TaskCompletionSource<Answer> Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CancellationToken Token;
        public int Cancelled;

        public Log(string format)
        {
            var folder = Directory.CreateDirectory(Path.Combine(Root, "scratch", "logs", Guid.NewGuid().ToString("N")));
            FileName = Path.Combine(folder.FullName, "inspector.jsonl");
            File.WriteAllText(FileName, "");
            Flow = new(FileName, new(TableSourceKind.AkagiLog, 226), format, this, TimeProvider.System, this);
        }

        public ValueTask<Answer> AskAsync(Request request, CancellationToken token)
        {
            Calls.Enqueue(request.DecisionId);
            var id = request.Akagi.ActionId;
            var answer = Answer.FromJson(JsonSerializer.Serialize(new
            {
                decision_id = request.DecisionId, action_id = id, fact_ids = new[] { "ukeire." + id }, reason = "合成"
            }));
            if (Hold is not { } gate) return ValueTask.FromResult(answer);
            Token = token;
            Started.SetResult(answer);
            return new(gate.Task);
        }

        public async Task Poll(string chunk = "", string? expected = null, int elapsedMs = 0)
        {
            if (chunk.Length > 0) File.AppendAllText(FileName, chunk);
            var result = await Flow.PollAsync();
            if (expected != null)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                while (result == null && Flow.IsPending)
                {
                    await Task.Delay(1, timeout.Token);
                    result = await Flow.PollAsync(timeout.Token);
                }
                Assert.True(result != null, $"missing {expected} {Flow.Sync} {Flow.ActiveKey}");
                Assert.Equal(expected, result.Key.DecisionId);
                Assert.Equal(TimeSpan.FromMilliseconds(elapsedMs), result.Elapsed);
                Assert.Equal(Flow.ActiveKey, result.Key);
                Assert.Equal(result.Key, result.Reference!.Key);
                Assert.Equal(ReferenceSource.BotReaction, result.Reference.Source);
                Assert.Equal(AdviceSource.Cloud, result.Source);
                Assert.Equal(result.Reference.Value.ActionId, result.Action.Id);
                Assert.DoesNotContain(expected, Shown);
                Shown.Add(expected);
                Assert.Null(await Flow.PollAsync());
            }
            else Assert.Null(result);
            Assert.False(Flow.IsPending);
            Assert.Equal(Shown, Calls.Skip(Cancelled).ToArray());
            using var exclusive = File.Open(FileName, FileMode.Open, FileAccess.Read, FileShare.None);
        }

        public async ValueTask DisposeAsync()
        {
            await Flow.DisposeAsync();
            File.Delete(FileName);
            File.Delete(FileName + ".new");
            Directory.Delete(Path.GetDirectoryName(FileName)!);
        }
    }

    [Theory]
    [InlineData("east_only")]
    [InlineData("hanchan")]
    public async Task Continuous(string format)
    {
        await using var log = new Log(format);
        int match = 0, stamp = 0, sequence = 0;
        int silentCount = 0;
        foreach (var plan in Read("TASK-226/matches.json").EnumerateArray()
            .Where(p => p.GetProperty("format").GetString() == format))
        {
            match++;
            var record = Read(plan.GetProperty("file").GetString()!);
            Assert.Equal(format, record.GetProperty("format").GetString());
            var events = record.GetProperty("events");
            Assert.Equal(plan.GetProperty("events").GetInt32(), events.GetArrayLength());
            var draws = plan.GetProperty("firstDraw").Deserialize<int[]>()!;
            var silent = plan.GetProperty("silent").Deserialize<int[]>()!;
            int hand = 0;
            var batch = new System.Text.StringBuilder();
            for (int i = 0; i < events.GetArrayLength(); i++)
            {
                var e = events[i];
                var type = e.GetProperty("type").GetString();
                if (type == "start_kyoku") hand++;
                batch.Append(Line(new { kind = "mjai_event", ts_ms = ++stamp, @event = e }));
                sequence++;
                bool draw = hand > 0 && draws[hand - 1] == i;
                if (!draw && type != "end_kyoku" && batch.Length < 16384) continue;
                await log.Poll(batch.ToString());
                batch.Clear();
                Assert.Equal(sequence, log.Flow.Snapshot!.Sequence);
                if (!draw) continue;
                Assert.Equal("tsumo", type);
                Assert.Equal(0, e.GetProperty("actor").GetInt32());
                var action = new { type = "dahai", actor = 0, pai = e.GetProperty("pai"), tsumogiri = true };
                var reply = Line(new { kind = "bot_reaction", ts_ms = ++stamp, actor_id = 0, trigger = e, action });
                sequence++;
                log.Now += TimeSpan.FromMilliseconds(25);
                var key = $"web-{match}/{hand}/{i}";
                if (silent.Contains(i))
                {
                    silentCount++;
                    Assert.Null(log.Flow.ActiveKey);
                    var state = log.Flow.Snapshot.State!;
                    var rules = new Rules();
                    Assert.Contains("buttons", rules.Inspect(state, new("draw", null, null, []), PassedWin.Clear, null).Legal.Reasons);
                    Assert.True(rules.Inspect(state, new("draw", null, null, ["riichi"]), PassedWin.Clear, null).Legal.Complete);
                    await log.Poll(reply);
                }
                else
                {
                    Assert.Equal(key, log.Flow.ActiveKey?.DecisionId);
                    await log.Poll(reply, key, 25);
                }
            }
            Assert.Equal(draws.Length, hand);
            await log.Poll(batch.ToString());
            Assert.Equal(SyncStatus.Waiting, log.Flow.Sync);
            Assert.Null(log.Flow.ActiveKey);
            Assert.Null(log.Flow.Snapshot);
        }
        Assert.Equal(8, match);
        Assert.Equal(format == "east_only" ? 2 : 1, silentCount);
        Assert.Equal(format == "east_only" ? 38 : 72, log.Shown.Count);
    }
}
