global using System;
global using System.Collections.Generic;
global using System.Threading;
global using System.Threading.Tasks;
using System.Text;
using System.Text.Json;
using MahjongCodex.App;

// Test-only child. Require a separate warmup and exactly one turn on this pipe.
Console.InputEncoding = Console.OutputEncoding = new UTF8Encoding(false);
using var peer = new SimulatedPeer();
int checks = 0, turns = 0;
while (Console.ReadLine() is { } line)
{
    var method = JsonElement.Parse(line).GetProperty("method").GetString();
    if (method == "account/read") ++checks;
    if (method == "turn/start" && (checks != 2 || ++turns != 1)) return;
    await peer.WriteAsync(line, default);
    int replies = method switch { "initialized" => 0, "turn/start" => 3, _ => 1 };
    for (int i = 0; i < replies; ++i) Console.WriteLine(await peer.ReadAsync(default));
}
