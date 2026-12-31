using System.Collections.Immutable;
using MahjongCodex.Domain;
using GameAction = MahjongCodex.Domain.Action;

namespace MahjongCodex.Desktop.Presentation;

public enum BaseLayout { Compact, Detailed }
public enum DisplayMode { Hidden, Status, Compact, Detailed }
public enum Opponent { Upper, Across, Lower }

public sealed record DisplayPreferences(TableSourceKind? Source = null, string? MatchFormat = null,
    string? DecisionMode = null, string? PlayStyle = null, int? TimeoutMs = null,
    BaseLayout Layout = BaseLayout.Compact, double? Opacity = null,
    string ToggleLayoutKey = "V", string ToggleVisibilityKey = "H", string HideKey = "Esc");

public sealed record SeatRisk(Opponent Seat, string? Text = null, bool? Riichi = null,
    string? RiverEvidence = null, string? Estimate = null)
{
    public string? Brief
    {
        get
        {
            if (RiverEvidence is not { } full || !full.Contains("同种牌已知可见")) return null;
            var count = System.Text.RegularExpressions.Regex.Match(full, "同种牌已知可见([0-4])张");
            var reason = full.Contains("该家曾舍同种牌") ? "曾打出同种牌" :
                full.Contains("该家立直后同种牌已通过") ? "立直后已通过" :
                full.Contains("未确认现物") ? "未确认现物" : "依据未知";
            return count.Success ? $"{reason} · 可见 {count.Groups[1].Value} 张（含手牌）" : reason;
        }
    }
}
public sealed record Improvement(Tile Tile, int? Unseen);
public sealed record CandidateEvidence(GameAction Action, int? Shanten = null, int? UnseenUpper = null,
    ImmutableArray<Improvement>? Improvements = null, ImmutableArray<SeatRisk>? Risks = null,
    string? PointsRange = null, string? PlacementGoal = null, string? Reason = null);

public sealed record HistoryKey(long Generation, string HandInstance, long Turn);
public sealed record HistoryEntry(HistoryKey Key, TableSourceKind Source, State? Position = null,
    GameAction? Recommended = null, AdviceSource? Origin = null, string? Reason = null,
    GameAction? Played = null, CandidateEvidence? Evidence = null);

public sealed record TrialSelection(DecisionKey Key, GameAction Action);
public sealed record Suggestion(DecisionKey Key, GameAction Action, AdviceSource Source,
    TimeSpan VerifiedAt, string? Reason = null, ReferenceSource? Reference = null);

/// <summary>One confirmed decision. All times share the host's monotonic origin.</summary>
public sealed record DisplayTurn(DecisionKey Key, TimeSpan Deadline, LegalActions Legal,
    bool? IsSelfTurn = null, Suggestion? Primary = null, Suggestion? Codex = null,
    Suggestion? Akagi = null, ImmutableArray<CandidateEvidence>? Candidates = null,
    TimeSpan? VerificationDeadline = null, string? ChoiceReason = null)
{
    public static bool SameMove(GameAction a, GameAction b)
    {
        var x = a.Move;
        var y = b.Move;
        return x.Kind == y.Kind && x.Tile == y.Tile && x.Target == y.Target &&
            x.Tsumogiri == y.Tsumogiri &&
            x.Consumed.Select(t => t.Code).Order(StringComparer.Ordinal)
                .SequenceEqual(y.Consumed.Select(t => t.Code).Order(StringComparer.Ordinal));
    }

    public bool Allows(GameAction action) => Legal.Complete && !Legal.Actions.IsDefaultOrEmpty &&
        Legal.Actions.Any(a => a.Id == action.Id && SameMove(a, action));

    public bool IsResponse => Legal.Complete && !Legal.Actions.IsDefaultOrEmpty &&
        Legal.Actions.Any(a => a.Kind is "chi" or "pon" or "daiminkan" or "ron" or "pass");

    private bool Valid(Suggestion? item, AdviceSource source, TimeSpan now) =>
        item != null && item.Source == source && Enum.IsDefined(source) && item.Key == Key &&
        item.VerifiedAt >= TimeSpan.Zero && item.VerifiedAt <= now &&
        item.VerifiedAt < (VerificationDeadline ?? Deadline) && now < Deadline &&
        ((item.Reference == null && source == AdviceSource.Offline) ||
         item.Reference == (Key.Session.Source == TableSourceKind.AkagiLog
            ? ReferenceSource.BotReaction : ReferenceSource.LocalWorker)) && Allows(item.Action);

    public bool HasDisagreement(TimeSpan now) =>
        Valid(Codex, AdviceSource.Cloud, now) && Valid(Akagi, AdviceSource.Akagi, now) &&
        !SameMove(Codex!.Action, Akagi!.Action);

    internal DisplayTurn Checked(TimeSpan now)
    {
        var primary = Primary != null && Valid(Primary, Primary.Source, now) &&
            !string.IsNullOrWhiteSpace(Primary.Reason) ? Primary : null;
        return this with
        {
            Primary = primary,
            ChoiceReason = primary == null ? null : ChoiceReason,
            Codex = Valid(Codex, AdviceSource.Cloud, now) ? Codex : null,
            Akagi = Valid(Akagi, AdviceSource.Akagi, now) ? Akagi : null,
            Candidates = Candidates is { IsDefault: false } rows
                ? rows.Where(c => Allows(c.Action)).ToImmutableArray() : null
        };
    }
}

/// <summary>Publish At(now) to live views. History and preferences never enter the live turn.</summary>
public sealed record DisplaySnapshot
{
    public TableSession? Session { get; init; }
    public DemoStatus? Demo { get; init; }
    public long? Sequence { get; init; }
    public SyncStatus? Sync { get; init; }
    public bool Live { get; init; }
    public bool Focused { get; init; }
    public bool Connected { get; init; }
    public bool TargetConfirmed { get; init; }
    public string? Status { get; init; }
    public State? Position { get; init; }
    public DisplayTurn? Turn { get; init; }
    public TrialSelection? Trial { get; init; }
    public DisplayPreferences? Preferences { get; init; }
    public ImmutableArray<HistoryEntry>? History { get; init; }
    public HistoryKey? SelectedHistory { get; init; }

    public bool IsPlayback => Demo != null && Session == null && !Live;

    // Used only by read-only views. Offline snapshots never become Ready.
    public DisplaySnapshot ForView(TimeSpan now)
    {
        if (!IsPlayback) return At(now);
        if (Demo!.Mode == "other" || Turn is not { } t || Position == null ||
            t.Deadline <= now || !t.Legal.Complete || t.Legal.Actions.IsDefaultOrEmpty ||
            (Demo.Mode == "call" ? !t.IsResponse : t.IsSelfTurn != true))
            return this with { Turn = null, Trial = null };
        Suggestion? Offline(Suggestion? s) => s is { Source: AdviceSource.Offline, Reference: null } &&
            s.Key == t.Key && t.Allows(s.Action) && s.VerifiedAt <= now ? s : null;
        return this with
        {
            Turn = t with { Primary = Offline(t.Primary), Codex = Offline(t.Codex), Akagi = Offline(t.Akagi),
                Candidates = t.Candidates?.Where(c => t.Allows(c.Action)).ToImmutableArray() },
            Trial = Trial?.Key == t.Key && t.Allows(Trial.Action) ? Trial : null
        };
    }

    public bool Split(TimeSpan now) => IsPlayback
        ? ForView(now).Turn is { Codex: { } c, Akagi: { } a } && !DisplayTurn.SameMove(c.Action, a.Action)
        : Turn?.HasDisagreement(now) == true;

    public bool Ready => Session != null && Connected && Live && Focused && TargetConfirmed &&
        Sync == SyncStatus.Synchronized;

    public bool OpponentRiichi => Position is { Riichi: { } flags } p &&
        flags.Where((_, seat) => seat != p.Self).Any(flag => flag == true);

    public DisplaySnapshot Revoke() => this with { Position = null, Turn = null, Trial = null };

    public DisplaySnapshot At(TimeSpan now)
    {
        if (!Ready || now < TimeSpan.Zero) return Revoke();
        if (Turn is not { } t) return this with { Trial = null };
        if (t.Key.Session != Session || string.IsNullOrWhiteSpace(t.Key.DecisionId) ||
            now >= t.Deadline || !t.Legal.Complete || t.Legal.Actions.IsDefaultOrEmpty ||
            Position == null || Position.Hand.Contains(null) || !(t.IsResponse || t.IsSelfTurn == true))
            return this with { Turn = null, Trial = null };

        return this with
        {
            Turn = t.Checked(now),
            Trial = Trial?.Key == t.Key && t.Allows(Trial.Action) ? Trial : null
        };
    }

    // Automatic baseline only. TASK-202 owns manual visibility and per-decision overrides.
    public DisplayMode AutomaticMode(TimeSpan now)
    {
        var current = ForView(now);
        if (!current.Ready && !current.IsPlayback) return DisplayMode.Hidden;
        if (current.Turn is not { } turn) return DisplayMode.Status;
        return turn.IsResponse || current.OpponentRiichi || current.Split(now) ||
            Preferences?.Layout == BaseLayout.Detailed ? DisplayMode.Detailed : DisplayMode.Compact;
    }
}

// Display metadata only. The simulated session never enters a live source or client.
public sealed record DemoStatus(string MatchTitle, string HandLabel, int TurnNumber,
    string? Settlement, string? FinalScores, bool Playing, string Mode,
    string? AkagiText = null, string? CodexText = null, string? ActualText = null,
    string? Explanation = null)
{
    public string? Exercise { get; init; }
}
