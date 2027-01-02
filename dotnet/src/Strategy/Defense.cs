using System.Collections.Immutable;
using System.Text.Json;
using MahjongCodex.Domain;
using MahjongCodex.Tiles;
using Action = MahjongCodex.Domain.Action;

namespace MahjongCodex.Strategy;

public sealed record Opponent(int Actor, bool? Riichi, ImmutableArray<string> River,
    ImmutableHashSet<string> Discarded, ImmutableHashSet<string> Passed, int MeldCount, string? Declaration)
{
    public bool Genbutsu(string code) => Discarded.Contains(new Tile(code).Base) || Passed.Contains(new Tile(code).Base);
}

public static class Defense
{
    public static ImmutableArray<Opponent> Opponents(State state, IEnumerable<Event> events)
    {
        var prefix = Event.Prefix(events, state.Self);
        var discarded = state.Discards.Select(row => row.Select(d => d.Tile.Base).ToHashSet()).ToArray();
        foreach (var group in state.Melds.SelectMany(row => row))
            if (group.Target is int from)
                discarded[from].Add(group.Kind == "kakan" ? group.Consumed[0].Base : group.Tile!.Base);

        var passed = Enumerable.Range(0, 4).Select(_ => new HashSet<string>()).ToArray();
        var declarations = new string?[4];
        if (prefix.Any(e => e.Kind is "ron" or "tsumo")) throw new ContractException("finished_hand");
        if (state.HistoryComplete == true && !prefix.IsEmpty)
        {
            int[] seen = new int[4];
            (int From, Discard Entry)? pending = null;
            foreach (var e in prefix)
            {
                if (e.Kind == "pass") continue;
                bool call = e.Kind is "chi" or "pon" or "daiminkan";
                if (pending is var (from, entry))
                {
                    if (call ? e.Move!.Target != from || e.Move.Tile != entry.Tile || e.Actor != entry.CalledBy
                        : entry.CalledBy != null || e.Kind is not ("draw" or "discard" or "riichi"))
                        throw new ContractException("call_mismatch");
                    // A single pass leaves the response window open.
                    for (int i = 0; i < 4; i++)
                        if (i != from && declarations[i] != null) passed[i].Add(entry.Tile.Base);
                    pending = null;
                }
                else if (call) throw new ContractException("missing_discard");
                if (e.Kind is not ("discard" or "riichi")) continue;
                int actor = e.Actor;
                var discard = state.Discards[actor].ElementAtOrDefault(seen[actor]++);
                if (discard == null || discard.Tile != e.Move!.Tile) throw new ContractException("river_mismatch");
                pending = (actor, discard);
                if (e.Kind != "riichi") continue;
                if (declarations[actor] != null || state.Riichi?[actor] == false)
                    throw new ContractException("riichi_conflict");
                if (state.Riichi?[actor] == true) declarations[actor] = discard.Tile.Code;
            }
            if (!seen.SequenceEqual(state.Discards.Select(row => row.Length))) throw new ContractException("river_mismatch");
        }
        return [.. Enumerable.Range(0, 4).Where(i => i != state.Self).Select(i =>
            new Opponent(i, state.Riichi?[i], [.. state.Discards[i].Select(d => d.Tile.Code)],
                [.. discarded[i]], [.. passed[i]], state.Melds[i].Length, declarations[i]))];
    }

    internal static Fact Make(int actor, string actionId, string text, string precision = "exact") =>
        Fact.FromJson(JsonSerializer.Serialize(new { actor, action_id = actionId, precision, text }));

    public static ImmutableDictionary<string, Fact> Facts(State state, IEnumerable<Action> actions,
        IEnumerable<Event> events, CancellationToken token = default)
    {
        var players = Opponents(state, events);
        var visible = TileMath.VisibleCounts(state);
        var risks = new RiskModel(state, players, visible);
        var facts = ImmutableDictionary.CreateBuilder<string, Fact>();
        var ids = new HashSet<string>();
        foreach (var action in actions)
        {
            token.ThrowIfCancellationRequested();
            state.ValidateAction(action);
            if (!ids.Add(action.Id)) throw new ContractException("duplicate_action_id");
            if (action.Kind is not ("discard" or "riichi")) continue;
            var tile = action.Move.Tile!;
            foreach (var p in players)
            {
                string reason = p.Discarded.Contains(tile.Base) ? "现物（该家曾舍同种牌）" :
                    p.Passed.Contains(tile.Base) ? "现物（该家立直后同种牌已通过）" : "未确认现物";
                string status = p.Riichi switch { true => "已立直", false => "未立直", null => "立直未知" };
                string key = $"{p.Actor}.{action.Id}";
                facts["defense." + key] = Make(p.Actor, action.Id,
                    $"舍{tile.Code}，同种牌已知可见{visible[tile.Base]}张（含手牌）。对座位{p.Actor}（{status}）{reason}。");
                var (exact, estimate) = risks.Assess(p, tile);
                facts["risk.exact." + key] = Make(p.Actor, action.Id, exact);
                facts["risk.estimate." + key] = Make(p.Actor, action.Id, estimate, "estimate");
            }
        }
        return facts.ToImmutable();
    }
}
