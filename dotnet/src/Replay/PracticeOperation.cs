using System.Text.RegularExpressions;
using MahjongCodex.Domain;

namespace MahjongCodex.Replay;

// Only closed, public event coordinates and normalized action codes cross the journal boundary.
public sealed record PracticeOperation(int Hand, long Seq, long EndSeq, string Trigger, int Actor,
    string? Tile, string Scope, string[] Choices, string? Suggested, string? Actual, string Outcome,
    int? MatchMs, int? DisplayMs, int ElapsedMs)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool UntilAction { get; init; }

    public static string Code(Move move, string? winningTile = null) => move.Kind switch
    {
        "pass" => "pass",
        "discard" or "riichi" => $"{move.Kind}:{move.Tile!.Code}:{(move.Tsumogiri == true ? "draw" : "hand")}",
        "tsumo" or "ron" => $"{move.Kind}:{move.Tile?.Code ?? winningTile}:{move.Target}",
        "ankan" => $"ankan:{Used(move)}",
        "kakan" => $"kakan:{move.Tile!.Code}:{Used(move)}",
        _ => $"{move.Kind}:{move.Tile!.Code}:{move.Target}:{Used(move)}"
    };

    static string Used(Move move) => string.Concat(move.Consumed.Select(t => t.Code).Order(StringComparer.Ordinal));
}

public static partial class PracticeJournal
{
    const string Face = "(?:[0-9][mps]|[1-7]z)";
    static readonly Regex MoveCode = new(
        $@"\A(?:pass|nine_terminals|(?:discard|riichi):{Face}:(?:draw|hand)|(?:ron|tsumo):{Face}:[0-3]|(?:chi|pon):{Face}:[0-3]:{Face}{{2}}|daiminkan:{Face}:[0-3]:{Face}{{3}}|ankan:{Face}{{4}}|kakan:{Face}:{Face}{{3}})\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    static void CheckOperations(PracticeGame game)
    {
        if (game.Operations == null) return;
        Require(game.Details != null && game.Operations.Length is > 0 and <= 16384);
        long seq = 0;
        int hand = 1;
        foreach (var op in game.Operations)
        {
            if (op is not { Choices.Length: <= 64, Actor: >= -1 and <= 3,
                Trigger:"tsumo" or "dahai" or "chi" or "pon" or "kakan" or "ankan" or "ryukyoku" or "hora" or "daiminkan",
                Scope:"choice" or "forced" or "uncertain" or "result" or "recovery",
                Outcome:"observed" or "unclaimed" or "interrupted" or "unknown" or "exhaustive" or "nine_terminals"
                    or "four_winds" or "four_riichi" or "four_kans" or "triple_ron",
                ElapsedMs: >= 0 and <= 7200000 })
                throw new InvalidDataException("operation");
            bool result = op.Scope == "result";
            Require((op.Actor == -1) == result && (op.Trigger == "ryukyoku") == result);
            if (result) Require(op.Tile == null && op.EndSeq == op.Seq && op.Actual == null &&
                op.Outcome is not ("unclaimed" or "interrupted"));
            else Require(op.Outcome is "observed" or "unknown" or "unclaimed" or "interrupted");
            Require(op.Hand >= hand && op.Hand <= game.Hands && op.Seq > seq && op.EndSeq >= op.Seq);
            if (op.Tile != null)
                try { _ = new Tile(op.Tile); }
                catch (ContractException ex) { throw new InvalidDataException("operation_tile",ex); }
            Require(op.Choices.All(x => x != null && MoveCode.IsMatch(x)) &&
                op.Choices.Distinct().Count() == op.Choices.Length);
            Require(op.Scope switch {
                "choice" => op.Choices.Length >= 2,
                "forced" => op.Choices.Length == 1,
                "result" => op.Trigger == "ryukyoku" && op.Choices.Length == 0,
                _ => true
            });
            Require(op.Actual == null || MoveCode.IsMatch(op.Actual));
            Require((op.Outcome == "observed") == (op.Actual != null));
            Require(op.Outcome != "unclaimed" || op.Choices.Contains("pass"));
            Require(op.Suggested == null ? !op.UntilAction && op.MatchMs == null && op.DisplayMs == null :
                op.Scope == "choice" && op.Choices.Contains(op.Suggested) &&
                op.MatchMs is >= 0 && (op.UntilAction || op.MatchMs < 5000) && op.MatchMs <= op.ElapsedMs &&
                (op.DisplayMs == null || op.DisplayMs >= op.MatchMs && (op.UntilAction || op.DisplayMs < 5000) &&
                    op.DisplayMs <= op.ElapsedMs));
            seq = op.Seq;
            hand = op.Hand;
        }
    }
}
