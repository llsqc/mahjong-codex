using System.Text.Json;
using System.Text.Json.Serialization;
using MahjongCodex.Domain;

namespace MahjongCodex.Replay;

public sealed record PracticeDetail(string Kind, int? MatchMs, bool Expired, int? DisplayMs, int ThinkMs,
    string[] Tiles, string? Draw, string[] Dora)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MissReason { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool UntilAction { get; init; }
}
public sealed record PracticeRound(string Wind, int Number, int Honba, int[] Scores, int[]? EndScores, string Result);

public static partial class PracticeJournal
{
    // Version-specific constructor parameters make every wire field mandatory, including explicit nulls.
    private sealed record Legacy(string Format, int Hands, PracticeDiscard[] Plays);
    private sealed record Detailed(string Format, int Hands, PracticeDiscard[] Plays, PracticeDetail[] Details,
        PracticeRound[] Rounds, int Self, int Recoveries)
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public PracticeOperation[]? Operations { get; init; }
    }
    private const int MaxV2Bytes = 2 * MaxBytes;

    private sealed record Recovered(Detailed Data, int LivePlays, int LiveOperations);

    private static byte[] Encode(PracticeGame game, long slot) =>
        game.LivePlays is int plays && game.LiveOperations is int operations
            ? JsonSerializer.SerializeToUtf8Bytes(new Entry<Recovered>(4, slot,
                new(new(game.Format, game.Hands, game.Plays, game.Details!, game.Rounds!, game.Self, game.Recoveries)
                    { Operations = game.Operations }, plays, operations)), Options) :
        game.Details == null
            ? JsonSerializer.SerializeToUtf8Bytes(new Entry<Legacy>(1, slot,
                new(game.Format, game.Hands, game.Plays)), Options)
            : JsonSerializer.SerializeToUtf8Bytes(new Entry<Detailed>(game.Operations == null ? 2 : 3, slot,
                new(game.Format, game.Hands, game.Plays, game.Details, game.Rounds!, game.Self, game.Recoveries) { Operations = game.Operations }), Options);

    private static PracticeGame Decode(ReadOnlySpan<byte> body, long slot)
    {
        var entry = JsonSerializer.Deserialize<Entry<JsonElement>>(body, Options);
        if (entry == null || entry.Slot != slot) throw new InvalidDataException("invalid_slot");
        if (entry.Version == 1)
        {
            Require(body.Length + System.Security.Cryptography.SHA256.HashSizeInBytes <= MaxBytes);
            var old = entry.Game.Deserialize<Legacy>(Options) ?? throw new InvalidDataException("missing_game");
            return new(old.Format, old.Hands, old.Plays);
        }
        Require(entry.Version is 2 or 3 or 4);
        var recovered = entry.Version == 4
            ? entry.Game.Deserialize<Recovered>(Options) ?? throw new InvalidDataException("missing_recovery") : null;
        if (recovered != null) Require(slot > 0 && recovered.Data != null);
        var data = recovered?.Data ?? entry.Game.Deserialize<Detailed>(Options) ?? throw new InvalidDataException("missing_game");
        if (entry.Version != 4) Require((entry.Version == 3) == (data.Operations != null));
        var game = new PracticeGame(data.Format, data.Hands, data.Plays)
        {
            LivePlays = recovered?.LivePlays, LiveOperations = recovered?.LiveOperations,
            Details = data.Details, Rounds = data.Rounds, Self = data.Self, Recoveries = data.Recoveries, Operations = data.Operations
        };
        CheckEvidence(game);
        if (recovered != null) CheckSources(game);
        return game;
    }

    private static PracticeGame Snapshot(PracticeGame game)
    {
        Require(game.LivePlays == null && game.LiveOperations == null);
        Require(game.Operations == null || game.Operations.Length is > 0 and <= 16384);
        game = game with {
            Plays = [.. game.Plays],
            Operations = game.Operations?.Select(o => o is { Choices.Length: <= 64 }
                ? o with { Choices = [.. o.Choices] } : throw new InvalidDataException("operation")).ToArray()
        };
        if (game.Details == null && game.Rounds == null)
        {
            Require(game.Self == 0 && game.Recoveries == 0);
            return game;
        }
        if (game.Details is not { Length: <= 4096 } details || game.Rounds is not { Length: <= 256 } rounds)
            throw new InvalidDataException("invalid_evidence");
        game = game with
        {
            Details = details.Select(d => d is { Tiles.Length: <= 14, Dora.Length: <= 5 }
                ? d with { Tiles = [.. d.Tiles], Dora = [.. d.Dora] }
                : throw new InvalidDataException("invalid_detail")).ToArray(),
            Rounds = rounds.Select(r => r is { Scores.Length: 4, EndScores: null or { Length: 4 } }
                ? r with { Scores = [.. r.Scores], EndScores = r.EndScores?.ToArray() }
                : throw new InvalidDataException("invalid_round")).ToArray()
        };
        CheckEvidence(game);
        return game;
    }

    private static void CheckEvidence(PracticeGame game)
    {
        if (game.Details is not { } details || game.Rounds is not { } rounds || game.Plays == null)
            throw new InvalidDataException("missing_evidence");
        Require(game.Self is >= 0 and <= 3 && game.Recoveries >= 0 &&
            details.Length == game.Plays.Length && rounds.Length == game.Hands);
        foreach (var r in rounds)
            Require(r is { Wind: "E" or "S" or "W" or "N", Number: >= 1 and <= 4, Honba: >= 0,
                Scores.Length: 4, EndScores: null or { Length: 4 },
                Result: "win" or "deal_in" or "other" or "draw" or "unknown" });
        for (int i = 0; i < details.Length; i++)
        {
            var d = details[i];
            if (d is not { Kind: "normal" or "riichi" or "locked", ThinkMs: >= 0 and <= 7200000,
                Tiles.Length: 0 or >= 2 and <= 14, Dora.Length: <= 5 })
                throw new InvalidDataException("invalid_detail");
            var play = game.Plays[i] ?? throw new InvalidDataException("missing_discard");
            if (play.Suggested == null)
                Require(!d.UntilAction && d.MatchMs == null && d.DisplayMs == null && !d.Expired &&
                    d.MissReason is null or "repeated_early" or "no_window" or "no_match");
            else
            {
                Require(d.MissReason == null && d.MatchMs is >= 0 && d.MatchMs <= d.ThinkMs && (d.UntilAction || d.MatchMs < 5000));
                Require(d.Expired == (!d.UntilAction && d.ThinkMs >= 5000));
                if (d.DisplayMs is int displayed)
                    Require(displayed >= d.MatchMs && (d.UntilAction || displayed < 5000) && displayed <= d.ThinkMs);
            }
            try
            {
                foreach (var tile in d.Tiles) _ = new Tile(tile);
                foreach (var tile in d.Dora) _ = new Tile(tile);
                if (d.Draw != null)
                {
                    _ = new Tile(d.Draw);
                    Require(d.Tiles.Length == 0 || d.Tiles.Contains(d.Draw));
                }
            }
            catch (ContractException ex) { throw new InvalidDataException("invalid_practice_tile", ex); }
        }
    }
}
