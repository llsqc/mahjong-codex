using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Parity;
using Xunit;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.Scoring.Tests;

public class ParityTests
{
    internal static readonly IReadOnlyDictionary<string, FixtureCase> Cases = Fixtures.Load();
    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    public static IEnumerable<object[]> Samples => Cases.Values.Where(c => c.Module is "actions" or "rules" or "score")
        .Select(c => new object[] { c.Id });

    [Theory]
    [MemberData(nameof(Samples))]
    public void Compare(string id)
    {
        var sample = Cases[id];
        var input = sample.Input;
        var state = State.FromJson(input.GetProperty("state").GetRawText());
        JsonElement Encode(object? value) => JsonSerializer.SerializeToElement(value, Options);
        IRules port = new Rules();
        if (sample.Module == "rules")
        {
            var outcome = input.GetProperty("outcome").Deserialize<Outcome>(Options);
            var settings = input.GetProperty("rules").Deserialize<MatchRules>(Options);
            sample.AssertExpected(Encode(new { phase = Match.Phase(state), transition = Match.Resolve(state, outcome, settings) }));
        }
        else if (sample.Module == "actions")
        {
            var settings = input.GetProperty("rules").Deserialize<ActionRules>(Options);
            var w = input.GetProperty("window");
            var window = new ActionWindow(w.GetProperty("phase").GetString()!,
                w.TryGetProperty("target", out var target) ? target.GetInt32() : null,
                w.TryGetProperty("tile", out var tile) ? new(tile.GetString()!) : null,
                [.. w.GetProperty("buttons").EnumerateArray().Select(b => b.GetString()!)]);
            var passed = Enum.Parse<PassedWin>(input.GetProperty("passed").GetString()!, true);
            var result = new Rules(settings).Inspect(state, window, passed, new());
            var legal = result.Legal;
            sample.AssertExpected(Encode(new
            {
                actions = legal.Actions.Select(a => a.Json), legal.Complete, legal.Reasons,
                result.Waits, result.RiverFuriten, passed = result.Passed.ToString().ToLowerInvariant()
            }));
            if (passed == PassedWin.Clear)
            {
                var actual = port.Enumerate(state, window, []);
                ParityAssert.Equal(id, sample.Expected.GetProperty("actions"), Encode(actual.Actions.Select(a => a.Json)));
                Assert.Equal(legal.Complete, actual.Complete);
                Assert.Equal(legal.Reasons.ToArray(), actual.Reasons.ToArray());
            }
        }
        else
        {
            var action = Action.FromJson(input.GetProperty("action").GetRawText());
            var d = Rules.Settle(state, action, new());
            sample.AssertExpected(Encode(d == null ? null : new
            {
                yaku = d.Yaku.Select(y => new object[] { y.Name, y.Value }),
                d.Score.Han, d.Score.Fu, d.Score.Yakuman, d.Score.Deltas, d.Basic, d.Dora, d.Red, d.Ura, d.Pot
            }));
            ParityAssert.Equal(id, Encode(d?.Score), Encode(port.Evaluate(state, action, [])));
        }
    }
}
