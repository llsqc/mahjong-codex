using System.ComponentModel;
using MahjongCodex.Domain;

namespace MahjongCodex.Desktop;

public sealed record StartSelection(TableSourceKind Source, string Format, DesktopSettings Preferences);

public sealed class SettingsViewModel(DesktopSettings settings) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public int SourceIndex { get; set; } = -1;
    public int FormatIndex { get; set; } = -1;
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
        return new(SourceIndex == 0 ? TableSourceKind.SteamVision : TableSourceKind.AkagiLog,
            FormatIndex == 0 ? "east_only" : "hanchan", new(PathText == "" ? null : PathText, Mode, ms, Style));
    }
}
