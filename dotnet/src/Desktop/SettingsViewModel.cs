using System.ComponentModel;
using MahjongCodex.Domain;

namespace MahjongCodex.Desktop;

public sealed record StartSelection(TableSourceKind Source, string Format, DesktopSettings Preferences);

public sealed class SettingsViewModel(DesktopSettings settings) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public int SourceIndex { get; set; } = settings.ToPreferences().Source switch
    {
        TableSourceKind.SteamVision => 0, TableSourceKind.AkagiLog => 1, _ => -1
    };
    public int FormatIndex { get; set; } = settings.ToPreferences().MatchFormat switch
    {
        "east_only" => 0, "hanchan" => 1, _ => -1
    };
    public string Mode { get; set; } = settings.DecisionMode;
    public string Style { get; set; } = settings.PlayStyle;
    public string Timeout { get; set; } = settings.TimeoutMs.ToString();
    public string PathText { get; set; } = settings.AkagiPath ?? "";
    public string SteamStatus { get; private set; } = "未就绪";
    public string LogStatus { get; private set; } = "未就绪";

    public void SetReady(TableSourceKind source, bool ready)
    {
        var label = ready ? "已就绪" : "未就绪";
        switch (source)
        {
            case TableSourceKind.SteamVision: SteamStatus = label; break;
            case TableSourceKind.AkagiLog: LogStatus = label; break;
            default: throw new ArgumentOutOfRangeException(nameof(source));
        }
        PropertyChanged?.Invoke(this, new(nameof(SteamStatus)));
        PropertyChanged?.Invoke(this, new(nameof(LogStatus)));
    }

    public StartSelection Confirm()
    {
        if (SourceIndex is not (0 or 1)) throw new SettingsException("select_source");
        if (FormatIndex is not (0 or 1)) throw new SettingsException("select_format");
        if (!int.TryParse(Timeout, out int ms)) throw new SettingsException("invalid_timeout");
        var source = SourceIndex == 0 ? TableSourceKind.SteamVision : TableSourceKind.AkagiLog;
        var format = FormatIndex == 0 ? "east_only" : "hanchan";
        var next = new DesktopSettings(PathText == "" ? null : PathText, Mode, ms, Style);
        if (settings.SchemaVersion == 2)
            next = next.WithPreferences(settings.ToPreferences() with
            {
                Source = source, MatchFormat = format, DecisionMode = Mode,
                TimeoutMs = ms, PlayStyle = next.PlayStyle
            });
        return new(source, format, next);
    }
}
