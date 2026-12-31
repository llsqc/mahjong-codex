using MahjongCodex.Domain;

namespace MahjongCodex.Decision;

/// <summary>Absolute instants on the reader's monotonic timeline. Keep one per trigger.</summary>
public sealed class ResponseBudget
{
    internal TableSnapshot Turn { get; }
    internal Opportunity Opportunity { get; }
    public TimeSpan Seen => Opportunity.Seen;
    public TimeSpan Deadline { get; }
    public TimeSpan Cutoff { get; }
    public TimeSpan PresentationDeadline { get; }
    public bool ShortTime { get; }

    public ResponseBudget(TableSnapshot turn, Opportunity opportunity)
    {
        Turn = turn;
        Opportunity = opportunity;
        var game = opportunity.GameDeadline ?? TimeSpan.MaxValue;
        if (Seen < TimeSpan.Zero || Seen > TimeSpan.MaxValue - TimeSpan.FromSeconds(5) || game < TimeSpan.Zero)
            throw new ContractException("budget_time");

        Deadline = Min(turn.Deadline, Min(game, Seen + TimeSpan.FromSeconds(5)));
        ShortTime = Deadline - Seen < TimeSpan.FromSeconds(3);
        PresentationDeadline = Min(Deadline, Seen + TimeSpan.FromMilliseconds(4500));
        // Leave room for presentation even when a snapshot expires before the game clock.
        var latest = PresentationDeadline - TimeSpan.FromMilliseconds(200);
        var limit = ShortTime ? latest : Min(latest, game - TimeSpan.FromMilliseconds(1500));
        Cutoff = limit < Seen ? Seen : limit;
    }

    private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;

    /// <summary>Remaining shared wait for reference, warmup, request and verification.</summary>
    public TimeSpan Remaining(IClock clock)
    {
        var now = clock.Now;
        return now < Seen || now >= Cutoff ? TimeSpan.Zero : Cutoff - now;
    }

    public bool CanPresent(DecisionKey? activeKey, IClock clock, CancellationToken token)
    {
        if (activeKey == null || !Turn.IsCurrent(activeKey, clock, token)) return false;
        var now = clock.Now;
        return now >= Seen && now <= PresentationDeadline && now < Deadline && !token.IsCancellationRequested;
    }
}

public sealed record BudgetResult(Advice? Advice, string Reason);
