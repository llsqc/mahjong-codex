using System;
using System.Text;
using System.Text.Json;
using System.Threading;

Console.InputEncoding = new UTF8Encoding(false, true);
var output = Console.OpenStandardOutput();
void Send(string value) => output.Write(Encoding.UTF8.GetBytes(value));
void Emit(object value) => Send(JsonSerializer.Serialize(value) + "\n");
void Stall() => Thread.Sleep(15000);

switch (args[0])
{
    case "eof": return;
    case "partial": Send("PRIVATE"); return;
    case "bad": Console.ReadLine(); Send("PRIVATE\n"); return;
    case "utf8": output.Write([0xff, 0x0a]); Stall(); return;
    case "large": Send(new string('x', 1048577)); Stall(); return;
    case "limit": Send(new string('x', 1048576) + "\r\n"); return;
    case "silent": Stall(); return;
    case "stall": Send(Environment.ProcessId + "\n"); Stall(); return;
    case "echo":
        Console.OpenStandardError().Write(new byte[4 * 1024 * 1024]);
        var bytes = Encoding.UTF8.GetBytes(Console.ReadLine()!);
        output.Write(bytes, 0, 3);
        Thread.Sleep(30);
        output.Write(bytes, 3, bytes.Length - 3);
        Send("\r\n{}\n");
        return;
    case "rpc": case "drop": break;
    default: return;
}

// Fixed synthetic transcript. Reject unexpected methods and any duplicate turn.
const string model = "gpt-6-luna";
foreach (var method in new[] { "initialize", "initialized", "config/read", "account/read",
    "account/rateLimits/read", "model/list", "thread/start", "mcpServerStatus/list", "turn/start" })
{
    var request = JsonElement.Parse(Console.ReadLine()!);
    if (request.GetProperty("method").GetString() != method) return;
    if (method == "initialized") continue;
    var id = request.GetProperty("id").GetInt32();
    void Reply(object result) => Emit(new { id, result });
    switch (method)
    {
        case "initialize": Reply(new { }); break;
        case "config/read": Reply(new { config = new { } }); break;
        case "account/read": Reply(new { account = new { type = "chatgpt", planType = "pro" } }); break;
        case "account/rateLimits/read": Reply(new { rateLimits = new { primary = new { usedPercent = 0 } } }); break;
        case "model/list": Reply(new { data = new[] { new { model, hidden = false } } }); break;
        case "thread/start":
            Reply(new { model, thread = new { id = "t", ephemeral = true }, modelProvider = "openai",
                approvalPolicy = "never", isolatedDynamicTools = true, sandbox = new { type = "readOnly", networkAccess = false } });
            break;
        case "mcpServerStatus/list": Reply(new { data = Array.Empty<int>(), nextCursor = (string?)null }); break;
        case "turn/start":
            if (args[0] == "drop") return;
            var text = JsonSerializer.Serialize(new { action_id = "a", decision_id = "sample/1/8",
                fact_ids = new[] { "f1" }, reason = "保留六七索两面搭子。" });
            Emit(new { method = "item/completed", @params = new { threadId = "t", turnId = "v",
                item = new { type = "agentMessage", text } } });
            Reply(new { turn = new { id = "v" } });
            Emit(new { method = "turn/completed", @params = new { threadId = "t", turn = new { id = "v", status = "completed" } } });
            break;
    }
}
