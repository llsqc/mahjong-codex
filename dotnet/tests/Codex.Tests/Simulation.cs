using System.Text.Json;
using MahjongCodex.Parity;

namespace MahjongCodex.Codex.Tests;

internal sealed class Timers : TimeProvider
{
    public ITimer? Current { get; private set; }
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        Current = new Alarm(callback, state, dueTime);

    public void Fire() => ((Alarm)Current!).Fire();
    public TimeSpan Due => ((Alarm)Current!).Due;

    private sealed class Alarm(TimerCallback callback, object? state, TimeSpan due) : ITimer
    {
        public TimeSpan Due => due;
        public void Fire() => callback(state);
        public bool Change(TimeSpan dueTime, TimeSpan period) => throw new NotSupportedException();
        public void Dispose() { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

internal sealed class Simulation : ISimulatedTransport
{
    public readonly ManualClock Clock = new();
    public readonly Timers Timer = new();
    public readonly List<string> Methods = [];
    public readonly Queue<string?> Lines = [];
    public string Mode = "";
    public string Answer = ClientTests.Answer;
    public JsonElement Turn;
    public bool Closed;
    public Action? Complete;
    private int threads;
    public DecisionClient Client(bool compact = false) => new(() => this, Clock, Timer, _ => TimeSpan.FromSeconds(5), compact);
    public void Dispose() => Closed = true;
    public Task<string?> ReadAsync(CancellationToken token)
    {
        if (Mode == "read" || Mode == "pending" && Lines.Count == 0) return new TaskCompletionSource<string?>().Task;
        var line = Lines.Dequeue();
        if (Lines.Count == 0 && Methods.Last() == "turn/start") Complete?.Invoke();
        return Task.FromResult(line);
    }

    public Task WriteAsync(string line, CancellationToken token)
    {
        var msg = JsonElement.Parse(line);
        var method = msg.GetProperty("method").GetString()!;
        Methods.Add(method);
        if (Mode == "write") return new TaskCompletionSource().Task;
        if (method == "initialized") return Task.CompletedTask;
        int id = msg.GetProperty("id").GetInt32();
        void Push(object value) => Lines.Enqueue(JsonSerializer.Serialize(value));
        void Reply(object result) => Push(new { id, result });
        void Notify(string name, object data) => Push(new { method = name, @params = data });
        switch (method)
        {
            case "initialize":
                if (Mode == "bad") Lines.Enqueue("PRIVATE");
                else if (Mode == "reject") Push(new { id, error = new { message = "PRIVATE" } });
                else if (Mode == "duplicate") Lines.Enqueue("""{"id":1,"id":1,"result":{}}""");
                else if (Mode == "wrong_rpc") { Push(new { id = id + 1, result = new { } }); Lines.Enqueue(null); }
                else Reply(new { });
                break;
            case "config/read":
                if (Mode == "mcp") Reply(new { config = new { mcp_servers = new { x = new { } } } });
                else Reply(new { config = new { } });
                break;
            case "account/read": Reply(new { account = new { type = Mode == "api" ? "apiKey" : "chatgpt", planType = "pro" } }); break;
            case "account/rateLimits/read":
                if (Mode == "unknown") Reply(new { rateLimits = new { } });
                else if (Mode == "bool") Reply(new { rateLimits = new { primary = new { usedPercent = true } } });
                else Reply(new { rateLimits = new { secondary = new { usedPercent = Mode == "exhausted" ? 100 : 7 } } });
                break;
            case "model/list": Reply(new { data = new[] { new { model = "gpt-6-luna", hidden = Mode == "hidden" } } }); break;
            case "thread/unsubscribe": Reply(new { }); break;
            case "thread/start":
                if (Mode != "reuse") threads++;
                Reply(new
                {
                    thread = new { id = $"t{threads}", ephemeral = true, turns = Array.Empty<int>() },
                    isolatedDynamicTools = true, model = "gpt-6-luna", modelProvider = "openai",
                    approvalPolicy = "never", sandbox = new { type = "readOnly", networkAccess = Mode == "unsafe" }
                });
                break;
            case "mcpServerStatus/list": Reply(new { data = Array.Empty<int>(), nextCursor = Mode == "cursor" ? "more" : null }); break;
            case "turn/start":
                Turn = msg.GetProperty("params");
                if (Mode == "pending") { Reply(new { turn = new { id = "one" } }); break; }
                if (Mode == "disconnect") { Lines.Enqueue(null); break; }
                if (Mode == "io") throw new IOException("PRIVATE");
                var threadId = $"t{threads}";
                const string turnId = "one";
                void Item(string tid, string turn, string text, string phase = "final_answer") =>
                    Notify("item/completed", new { threadId = tid, turnId = turn, item = new { type = "agentMessage", text, phase } });
                Item("old", turnId, "PRIVATE");
                Item(threadId, "old", "PRIVATE");
                Item(threadId, turnId, "PRIVATE", "commentary");
                Notify("item/agentMessage/delta", new { threadId, turnId, delta = "x" });
                if (Mode == "approval") Push(new { id = 99, method = "request" });
                if (Mode == "changed") Notify("account/updated", new { authMode = "apiKey" });
                if (Mode == "limit") Notify("account/rateLimits/updated", new { rateLimits = new { primary = new { usedPercent = 100 } } });
                if (Mode == "tool") Notify("item/started", new { threadId, turnId, item = new { type = "commandExecution" } });
                if (Mode == "reroute") Notify("model/rerouted", new { threadId, turnId });
                if (Mode != "missing") Item(threadId, turnId, Answer);
                Reply(new { turn = new { id = turnId } });
                if (Mode == "double") Item(threadId, turnId, Answer);
                Notify("turn/completed", new { threadId, turn = new { id = turnId, status = Mode == "failed" ? "failed" : "completed" } });
                break;
            default: throw new NotSupportedException();
        }
        return Task.CompletedTask;
    }
}
