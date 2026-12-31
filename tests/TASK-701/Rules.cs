using System.Globalization;
using MahjongCodex.Domain.Validation;
using static Local;

static class Rules
{
    static readonly HashSet<string> Codes = [
        "no_table", "uncalibrated", "uncertain", "invalid_frame", "unknown_tile", "occluded",
        "inconsistent", "missing", "desync", "geometry", "unstable", "low_confidence", "unreadable", "signal_lost"
    ];

    static bool Seat(string region, string prefix) => region.Length == prefix.Length + 1 &&
        region.StartsWith(prefix, StringComparison.Ordinal) && region[^1] is >= '0' and <= '3';

    static bool Number(string value) => value is { Length: > 0 and <= 6 } &&
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) &&
        n is >= 0 and <= 100000 && n.ToString(CultureInfo.InvariantCulture) == value;

    static bool Tile(string value) => value is { Length: 2 } && (value[0] switch
    {
        'm' or 'p' or 's' => value[1] is >= '0' and <= '9',
        'z' => value[1] is >= '1' and <= '7',
        _ => false
    });

    public static void Validate(Sample f)
    {
        Require(f.Seq is >= 0 and <= 999999999999 && f.Millis is >= 0 and <= long.MaxValue - 2000 && f.Width is > 0 and <= 32768 &&
            f.Height is > 0 and <= 32768 && f.Dpi is > 0 and <= 1536 && f.LatencyMs >= 0, "sample");
        var o = f.Observation;
        Require(o.Readings.Length <= 18, "regions");
        Require(o.Issues.Length <= 16 && o.Issues.All(Codes.Contains), "issues");
        var seen = new HashSet<string>();
        foreach (var r in o.Readings)
        {
            var region = r.Region;
            bool numbers = region is "center" or "timer" or "buttons" || Seat(region, "score_");
            Require((numbers || region is "hand" or "draw" or "dora" ||
                Seat(region, "river_") || Seat(region, "meld_")) && seen.Add(region), "region");
            var b = r.Bounds;
            Require(b.X >= 0 && b.Y >= 0 && b.Width > 0 && b.Height > 0 &&
                b.X <= f.Width - b.Width && b.Y <= f.Height - b.Height, "bounds");
            Require(r.Confidence is >= 0 and <= 1 && r.Values.Length <= 48 &&
                (numbers ? r.Values.All(Number) : r.Values.All(Tile)), "reading");
        }
    }

    public static IEnumerable<string> Changes(Sample? previous, Sample current)
    {
        var old = previous?.Observation;
        var now = current.Observation;
        if (old?.Table != now.Table) yield return now.Table ? "进入牌桌" : "等待牌桌";
        if ((old?.End ?? false) != now.End) yield return now.End ? "对局结束" : "离开结算";
        if (!now.Issues.SequenceEqual(old?.Issues ?? []))
            yield return now.Issues.Length == 0 ? "识别恢复" : "识别异常";
        if (!now.Table) yield break;
        var prior = old?.Readings.ToDictionary(r => r.Region) ?? [];
        var emitted = new HashSet<string>();
        foreach (var r in now.Readings)
        {
            if (prior.Remove(r.Region, out var last) && r.Values.SequenceEqual(last.Values)) continue;
            var label = r.Region switch
            {
                "hand" => "手牌变化",
                "draw" => "摸牌变化",
                "dora" => "宝牌变化",
                "center" => "局况变化",
                "buttons" => "操作变化",
                "timer" => "计时变化",
                var region when Seat(region, "river_") => "牌河变化",
                var region when Seat(region, "meld_") => "副露变化",
                _ => "积分变化"
            };
            if (emitted.Add(label)) yield return label;
        }
        if (prior.Count > 0) yield return "识别区域减少";
    }
}
