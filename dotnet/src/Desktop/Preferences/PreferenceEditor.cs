using System.ComponentModel;
using System.Globalization;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;

namespace MahjongCodex.Desktop.Preferences;

public sealed class PreferenceEditor(DisplayCommands commands) : INotifyPropertyChanged, IDisplaySink
{
    private DisplayPreferences saved = PreferenceRules.Defaults;
    private DisplayPreferences draft = PreferenceRules.Defaults;
    private string budget = "5000";
    public event PropertyChangedEventHandler? PropertyChanged;
    public string Message { get; private set; } = "";
    public string? FirstError { get; private set; }
    public bool HasSave => commands.SavePreferences != null;
    public TableSourceKind? Source { get => draft.Source; set => Change(draft with { Source = value }); }
    public string? Format { get => draft.MatchFormat; set => Change(draft with { MatchFormat = value }); }
    public string? Mode { get => draft.DecisionMode; set => Change(draft with { DecisionMode = value }); }
    public string? Style { get => draft.PlayStyle; set => Change(draft with { PlayStyle = value }); }
    public string Budget
    {
        get => budget;
        set
        {
            budget = value;
            Change(draft with { TimeoutMs = int.TryParse(value, NumberStyles.None,
                CultureInfo.InvariantCulture, out var ms) && value.All(char.IsAsciiDigit) ? ms : null });
        }
    }
    public BaseLayout Layout { get => draft.Layout; set => Change(draft with { Layout = value }); }
    public double Alpha { get => draft.Opacity ?? 1; set => Change(draft with { Opacity = value }); }
    public string LayoutKey { get => draft.ToggleLayoutKey; set => Change(draft with { ToggleLayoutKey = value }); }
    public string VisibilityKey { get => draft.ToggleVisibilityKey; set => Change(draft with { ToggleVisibilityKey = value }); }
    public string HideKey { get => draft.HideKey; set => Change(draft with { HideKey = value }); }
    public int LayoutIndex { get => (int)Layout; set => Layout = (BaseLayout)value; }
    public bool Detailed => Layout == BaseLayout.Detailed;

    private void Notify() => PropertyChanged?.Invoke(this, new(null));
    private void Change(DisplayPreferences value)
    {
        draft = value;
        Message = "";
        FirstError = null;
        Notify();
    }

    private void Restore(DisplayPreferences value)
    {
        budget = value.TimeoutMs?.ToString(CultureInfo.InvariantCulture) ?? "";
        Change(value);
    }

    public void Present(DisplaySnapshot snapshot)
    {
        var p = snapshot.Preferences ?? new();
        var next = p with
        {
            DecisionMode = p.DecisionMode ?? "deep", PlayStyle = p.PlayStyle ?? "balanced",
            TimeoutMs = p.TimeoutMs ?? 5000, Opacity = p.Opacity ?? 1
        };
        if (next != saved) Restore(saved = next);
    }

    public void Cancel() => Restore(saved);
    public void Reset() => Restore(PreferenceRules.Defaults);

    public bool Save()
    {
        var errors = PreferenceRules.Errors(draft).ToArray();
        FirstError = errors.FirstOrDefault().Field;
        if (errors.Length > 0) Message = string.Join("。", errors.Select(e => e.Message).Distinct());
        else
        {
            var next = PreferenceRules.Validate(draft);
            try
            {
                if (commands.SavePreferences is { } save && save.CanExecute(next))
                {
                    save.Execute(next);
                    Restore(saved = next);
                    Message = "偏好已保存。启动前仍需确认目标。";
                    Notify();
                    return true;
                }
                Message = "当前无法保存，请稍后重试。";
            }
            catch (SettingsException e)
            {
                Message = e.Message switch
                {
                    "write_failed" => "写入失败，请检查写入权限后重试。",
                    "key_conflict" => "快捷键已被占用，请更换。",
                    "unsupported_version" => "配置版本不受支持，原文件已保留。",
                    _ => "无法读取或验证配置，原文件已保留。请检查配置后重试。"
                };
            }
        }
        Notify();
        return false;
    }
}
