using System.Windows.Input;

namespace MahjongCodex.Desktop.Presentation;

public interface IDisplaySink
{
    void Present(DisplaySnapshot snapshot);
}

// Commands act only on the assistant. No gameplay or input injection port.
public sealed record DisplayCommands(ICommand? ConfirmTarget = null, ICommand? Stop = null,
    ICommand? ToggleLayout = null, ICommand? ToggleVisibility = null, ICommand? Hide = null,
    ICommand? SelectTrial = null, ICommand? ResetTrial = null, ICommand? SelectHistory = null,
    ICommand? SavePreferences = null, ICommand? DemoCommand = null);

// ContentControl.Content accepts each independently composed WPF view.
public sealed record ViewSlots(object? Comparison = null, object? Preferences = null,
    object? History = null, object? Playback = null);
