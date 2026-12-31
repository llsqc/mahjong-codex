using System.Text.Json;
using MahjongCodex.Codex;

namespace MahjongCodex.App.Tests;

// In-memory protocol fixture adapted from TASK-093. No external I/O.
internal sealed class Transport : ISimulatedTransport
{
    private readonly Queue<string> lines = [];
    private int threads;
    public int Turns;
    public JsonElement Request;
    public bool Hold;
    private CancellationToken readToken;
    public bool Cancelled => readToken.IsCancellationRequested;
    public readonly TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public readonly TaskCompletionSource Stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public readonly TaskCompletionSource<string?> Late = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Dispose() => Stopped.TrySetResult();

    public Task<string?> ReadAsync(CancellationToken token)
    {
        if (lines.TryDequeue(out var line)) return Task.FromResult<string?>(line);
        readToken = token;
        Started.TrySetResult();
        return Late.Task; // Intentionally ignore cancellation to exercise late delivery.
    }

    public Task WriteAsync(string line, CancellationToken token)
    {
        var message = JsonElement.Parse(line);
        var method = message.GetProperty("method").GetString();
        if (method == "initialized") return Task.CompletedTask;
        int id = message.GetProperty("id").GetInt32();
        void Send(object obj) => lines.Enqueue(JsonSerializer.Serialize(obj));
        void Reply(object result) => Send(new { id, result });
        switch (method)
        {
            case "initialize": case "thread/unsubscribe": Reply(new { }); break;
            case "config/read": Reply(new { config = new { } }); break;
            case "account/read": Reply(new { account = new { type = "chatgpt", planType = "pro" } }); break;
            case "account/rateLimits/read": Reply(new { rateLimits = new { primary = new { usedPercent = 1 } } }); break;
            case "model/list": Reply(new { data = new[] { new { model = "gpt-6-luna", hidden = false } } }); break;
            case "mcpServerStatus/list": Reply(new { data = Array.Empty<int>(), nextCursor = (string?)null }); break;
            case "thread/start":
                Reply(new
                {
                    thread = new { id = $"t{++threads}", ephemeral = true, turns = Array.Empty<int>() },
                    isolatedDynamicTools = true, model = "gpt-6-luna", modelProvider = "openai",
                    approvalPolicy = "never", sandbox = new { type = "readOnly", networkAccess = false }
                });
                break;
            case "turn/start":
                Request = JsonElement.Parse(message.GetProperty("params").GetProperty("input")[0].GetProperty("text").GetString()!);
                Turns++;
                Reply(new { turn = new { id = "one" } });
                if (Hold) break;
                var text = JsonSerializer.Serialize(new
                {
                    decision_id = Request.GetProperty("decision_id").GetString(),
                    action_id = "a2", fact_ids = new[] { "ukeire.a2" }, reason = "合成"
                });
                var threadId = $"t{threads}";
                Send(new { method = "item/completed", @params = new { threadId, turnId = "one",
                    item = new { type = "agentMessage", text, phase = "final_answer" } } });
                Send(new { method = "turn/completed", @params = new { threadId, turn = new { id = "one", status = "completed" } } });
                break;
            default: throw new InvalidOperationException();
        }
        return Task.CompletedTask;
    }
}
