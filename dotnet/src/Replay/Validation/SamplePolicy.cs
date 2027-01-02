using System.Globalization;
using MahjongCodex.Domain.Validation;

namespace MahjongCodex.Replay;

public sealed partial class ValidationJournal
{
    private static readonly HashSet<string> Issues = new(StringComparer.Ordinal)
    {
        "no_table", "uncalibrated", "uncertain", "invalid_frame", "unknown_tile", "occluded", "inconsistent",
        "missing", "desync", "geometry", "unstable", "low_confidence", "unreadable", "signal_lost"
    };

    private static void Require(bool valid)
    {
        if (!valid) throw new InvalidDataException("invalid_validation_journal");
    }

    private static void Check(Sample s, Sample? last)
    {
        ArgumentNullException.ThrowIfNull(s);
        Require(s.Seq is >= 0 and <= 999999999999 && s.Millis is >= 0 and <= long.MaxValue - 2000 &&
            (last == null || s.Seq > last.Seq && s.Millis >= last.Millis) &&
            s.Width is > 0 and <= 32768 && s.Height is > 0 and <= 32768 &&
            s.Dpi is > 0 and <= 1536 && s.LatencyMs >= 0);
        var o = s.Observation;
        if (o is not { Readings.Length: <= 18, Issues.Length: <= 16 })
            throw new InvalidDataException("invalid_observation");
        Require(o.Issues.All(Issues.Contains));
        var regions = new HashSet<string>(StringComparer.Ordinal);
        foreach (var r in o.Readings)
        {
            if (r is not { Bounds: { } b, Values.Length: <= 48, Confidence: >= 0 and <= 1 })
                throw new InvalidDataException("invalid_reading");
            Require(regions.Add(r.Region) && b.X >= 0 && b.Y >= 0 && b.Width > 0 && b.Height > 0 &&
                b.X <= s.Width - b.Width && b.Y <= s.Height - b.Height);
            Func<string, bool> allowed = r.Region switch
            {
                "hand" or "draw" or "dora" or "river_0" or "river_1" or "river_2" or "river_3"
                    or "meld_0" or "meld_1" or "meld_2" or "meld_3" => Tile,
                "score_0" or "score_1" or "score_2" or "score_3" or "timer" or "buttons" or "center" => Number,
                _ => throw new InvalidDataException("invalid_region")
            };
            Require(r.Values.All(v => v is { Length: > 0 and <= 12 } && allowed(v)));
        }
    }

    private static bool Tile(string v) => v is ['m' or 'p' or 's', >= '0' and <= '9'] or ['z', >= '1' and <= '7'];
    private static bool Number(string v) =>
        int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out int n) &&
        n is >= 0 and <= 100000 && n.ToString(CultureInfo.InvariantCulture) == v;

    private static string[] Changes(Observation? last, Observation current)
    {
        List<string> changes = [];
        if (last?.Table != current.Table) changes.Add(current.Table ? "进入牌桌" : "等待牌桌");
        if (current.End && last?.End != true) changes.Add("对局结束");
        if (last?.End == true && !current.End) changes.Add("离开结算");
        if (current.Issues.Length != 0 && (last == null || !current.Issues.SequenceEqual(last.Issues)))
            changes.Add("识别异常");
        if (last?.Issues.Length > 0 && current.Issues.Length == 0) changes.Add("识别恢复");
        if (current.Table)
        {
            foreach (var r in current.Readings)
            {
                var prior = last?.Readings.FirstOrDefault(p => p.Region == r.Region);
                if (prior != null && prior.Values.SequenceEqual(r.Values)) continue;
                changes.Add(r.Region switch
                {
                    "hand" => "手牌变化", "draw" => "摸牌变化", "dora" => "宝牌变化",
                    "center" => "局况变化", "buttons" => "操作变化", "timer" => "计时变化",
                    _ when r.Region.StartsWith("river_", StringComparison.Ordinal) => "牌河变化",
                    _ when r.Region.StartsWith("meld_", StringComparison.Ordinal) => "副露变化",
                    _ => "积分变化"
                });
            }
            if (last?.Readings.Any(p => !current.Readings.Any(r => p.Region == r.Region)) == true)
                changes.Add("识别区域减少");
        }
        return changes.Distinct().ToArray();
    }
}
