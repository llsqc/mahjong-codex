using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using MahjongCodex.Domain;

namespace MahjongCodex.GameState;

public static class Snapshots
{
    // A structured observation alone never attests to a local-worker prefix.
    public static TableSnapshot Observe(TableSession session, long sequence, bool live, State state,
        string decisionId, ActionWindow window, TimeSpan deadline, IRules rules)
    {
        if (session.Source != TableSourceKind.SteamVision) throw new ContractException("source");
        int kans = state.Melds.SelectMany(g => g).Count(m => m.Kind is "ankan" or "daiminkan" or "kakan");
        if (state.MatchFormat == "unknown" || state.Hand.Contains(null) || state.RoundWind == null ||
            state.RoundNumber == null || state.Honba == null || state.Sticks == null || state.Dealer == null ||
            state.Scores.Contains(null) || state.Riichi == null || state.Riichi.Value.Contains(null) ||
            state.DoraIndicators.Length != kans + 1 || state.DoraIndicators.Contains(null) || state.HistoryComplete != true ||
            state.Remaining == null || state.RuleProfile == null ||
            state.Melds.Where((row, a) => state.Riichi.Value[a] == true && row.Any(g => g.Kind != "ankan")).Any())
            return new(session, sequence, SyncStatus.Desynchronized, live);
        var legal = live ? rules.Enumerate(state, window, []) : null;
        if (legal is not { Complete: true, Actions.Length: > 0 }) legal = null;
        return new(session, sequence, SyncStatus.Synchronized, live, state,
            decisionId: legal == null ? null : decisionId, legal: legal, deadline: deadline);
    }

    public static State Manual(IReadOnlyDictionary<string, string> options, string profile)
    {
        try
        {
            if (options.Values.Any(v => v.Any(char.IsControl))) throw Invalid();
            string Field(string name, string fallback) => options.GetValueOrDefault("--" + name, fallback);
            string format = Field("format", "east_only") switch
            {
                "1" or "东风战" or "east_only" => "east_only",
                "2" or "半庄战" or "hanchan" => "hanchan",
                _ => throw Invalid()
            };
            var hand = Tiles(options["--hand"]);
            var draw = Tiles(options["--draw"]).Single();
            if (hand.Length != 13) throw Invalid();
            string? wind = null;
            int? number = null, honba = null, sticks = null, dealer = null;
            if (options.TryGetValue("--round", out var round))
            {
                var parts = round.ToUpperInvariant().Split(',');
                if (!Regex.IsMatch(parts[0], "^[ESWN][1-4]$") || parts.Length is not (1 or 4)) throw Invalid();
                wind = parts[0][..1];
                number = parts[0][1] - '0';
                if (parts.Length == 4) (honba, sticks, dealer) = (Number(parts[1]), Number(parts[2]), Number(parts[3]));
            }
            var flags = Field("riichi", "?,?,?").Split(',').Select(x => x.Trim() switch
            {
                "1" => true, "0" => false, "?" => (bool?)null, _ => throw Invalid()
            }).Prepend(false);
            List<object>[] groups = [[], [], [], []];
            if (options.TryGetValue("--melds", out var melds))
            foreach (var item in melds.Split(';'))
            {
                var fields = item.Trim().Split(':');
                if (fields[0] is not ("1" or "2" or "3")) throw Invalid();
                var row = groups[fields[0][0] - '0'];
                if (fields is [_, "ankan", var used]) row.Add(new { kind = "ankan", consumed = Tiles(used) });
                else if (fields is [_, var kind, var from, var called, var codes])
                    row.Add(new { kind, target = Number(from), tile = Tiles(called).Single(), consumed = Tiles(codes) });
                else throw Invalid();
            }
            var state = State.FromJson(JsonSerializer.Serialize(new
            {
                match_format = format, round_wind = wind, round_number = number, honba, sticks, dealer,
                self = 0, scores = Field("scores", "?,?,?,?").Split(',').Select(Number),
                hand = hand.Append(draw), draw, riichi = flags, melds = groups,
                discards = Field("rivers", "-/-/-/-").Split('/').Select(River),
                dora_indicators = Tiles(Field("dora", "")), rule_profile = profile,
                history_complete = false, remaining = (int?)null
            }));
            if (state.Melds.SelectMany(g => g).Count(g => g.Kind is "ankan" or "daiminkan" or "kakan") > 4 ||
                state.Melds.Where((row, a) => state.Riichi!.Value[a] == true && row.Any(g => g.Kind != "ankan")).Any())
                throw Invalid();
            return state;
        }
        catch (Exception e) when (e is FormatException or KeyNotFoundException or InvalidOperationException or OverflowException)
        {
            throw Invalid();
        }
    }

    private static ContractException Invalid() => new("manual_input");
    private static int? Number(string text) => text.Trim() == "?" ? null : int.Parse(text, CultureInfo.InvariantCulture);
    private static string[] Tiles(string text)
    {
        List<string> result = [];
        foreach (var chunk in text.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!Regex.IsMatch(chunk, "^([0-9]+[mps]|[1-7]+z)+$", RegexOptions.NonBacktracking)) throw Invalid();
            foreach (Match match in Regex.Matches(chunk, "([0-9]+)([mpsz])"))
                result.AddRange(match.Groups[1].Value.Select(rank => rank + match.Groups[2].Value));
        }
        return [.. result];
    }

    private static IEnumerable<object> River(string row)
    {
        if (row.Trim() == "-") yield break;
        foreach (var token in row.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Split('@') is [var code, var caller])
                yield return new { tile = Tiles(code).Single(), called_by = Number(caller) ?? throw Invalid() };
            else foreach (var tile in Tiles(token)) yield return tile;
        }
    }
}
