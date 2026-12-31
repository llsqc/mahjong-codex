using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;

namespace MahjongCodex.Desktop.Preferences;

public static class PreferenceRules
{
    public static DisplayPreferences Defaults { get; } = new(DecisionMode: "deep",
        PlayStyle: "balanced", TimeoutMs: 5000, Opacity: 1);

    public static string Normalize(string? key)
    {
        var text = key?.Trim();
        if (string.Equals(text, "Escape", StringComparison.OrdinalIgnoreCase) || string.Equals(text, "Esc", StringComparison.OrdinalIgnoreCase)) return "Esc";
        if (text is { Length: 1 } && char.IsAsciiLetter(text[0])) return text.ToUpperInvariant();
        throw new SettingsException("invalid_key");
    }

    internal static DisplayPreferences Keys(DisplayPreferences p)
    {
        var layout = Normalize(p.ToggleLayoutKey);
        var visibility = Normalize(p.ToggleVisibilityKey);
        var hide = Normalize(p.HideKey);
        if (layout == visibility || layout == hide || visibility == hide)
            throw new SettingsException("key_conflict");
        return p with { ToggleLayoutKey = layout, ToggleVisibilityKey = visibility, HideKey = hide };
    }

    internal static IEnumerable<(string Field, string Message)> Errors(DisplayPreferences p) =>
        Errors(p, demo: false);

    internal static IEnumerable<(string Field, string Message)> Errors(DisplayPreferences p, bool demo)
    {
        if ((!demo || p.Source != null) && p.Source is not (TableSourceKind.SteamVision or TableSourceKind.AkagiLog))
            yield return ("Source", "请选择牌局来源");
        if ((!demo || p.MatchFormat != null) && p.MatchFormat is not ("east_only" or "hanchan")) yield return ("Format", "请选择赛制");
        if (p.DecisionMode is not ("deep" or "smart" or "fast")) yield return ("Mode", "请选择决策模式");
        if (p.PlayStyle is not ("balanced" or "safe" or "high_value")) yield return ("Style", "请选择策略风格");
        if (p.TimeoutMs is not (>= 1 and <= 5000)) yield return ("Budget", "响应预算须为 1–5000 的整数");
        if (!Enum.IsDefined(p.Layout)) yield return ("Layout", "请选择基础布局");
        if (p.Opacity is not (>= .5 and <= 1)) yield return ("Alpha", "不透明度须为 50%–100%");
        var seen = new HashSet<string>();
        foreach (var (field, key) in new[] { ("LayoutKey", p.ToggleLayoutKey),
            ("VisibilityKey", p.ToggleVisibilityKey), ("HideKey", p.HideKey) })
        {
            string? value;
            try { value = Normalize(key); }
            catch (SettingsException) { value = null; }
            if (value == null) yield return (field, "快捷键只支持单个英文字母或 Esc");
            else if (!seen.Add(value)) yield return (field, "快捷键不能重复");
        }
    }

    public static DisplayPreferences Validate(DisplayPreferences p)
    {
        if (Errors(p).Any()) throw new SettingsException("invalid_preferences");
        return Keys(p);
    }
}
