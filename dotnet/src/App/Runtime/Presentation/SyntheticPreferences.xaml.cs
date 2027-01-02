using System.Windows;
using System.Windows.Controls;
using MahjongCodex.Desktop.Preferences;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Domain;

namespace MahjongCodex.App.Runtime.Presentation;

public partial class SyntheticPreferences : UserControl, IDisplaySink
{
    private readonly PreferenceEditor editor;
    internal event System.Action? Home;

    internal SyntheticPreferences(DisplayCommands commands)
    {
        InitializeComponent();
        DataContext = editor = new(commands);
    }

    public void Present(DisplaySnapshot frame)
    {
        // The settings schema requires a format. Only the selector starts a session.
        var prefs = frame.Preferences ?? PreferenceRules.Defaults;
        editor.Present(frame with { Preferences = prefs with
        {
            Source = TableSourceKind.AkagiLog, MatchFormat = prefs.MatchFormat ?? "east_only"
        }});
    }

    private void Cancel(object sender, RoutedEventArgs e) => editor.Cancel();
    private void Back(object sender, RoutedEventArgs e) { editor.Cancel(); Home?.Invoke(); }
    private void Save(object sender, RoutedEventArgs e) { if (editor.Save()) Home?.Invoke(); }
}
