using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using MahjongCodex.Desktop.Theme;
using MahjongCodex.Desktop.Presentation;

namespace MahjongCodex.Desktop.MainPanel;

public partial class MainPanelWindow : Window, IDisplaySink
{
    private readonly PanelModel model;
    private bool closed;

    public MainPanelWindow(ViewSlots slots, DisplayCommands commands, bool managed = false)
    {
        model = new(slots, commands) { Managed = managed };
        InitializeComponent();
        DataContext = model;
        Surface.SizeChanged += (_, e) => model.Resize(e.NewSize.Width);
        Surface.SelectionChanged += (_, e) =>
        {
            if (e.OriginalSource == Surface)
                (Surface.Template?.FindName("Scroll", Surface) as ScrollViewer)?.ScrollToTop();
        };
        Closed += (_, _) =>
        {
            closed = true;
            model.Present(new());
        };
    }

    // Resolve the same-assembly TileFace in C# to avoid WPF temporary assembly lookup.
    private void LoadTile(object sender, RoutedEventArgs e)
    {
        if (sender is not ContentControl { Content: null } host) return;
        var face = new TileFace();
        face.SetBinding(TileFace.TileProperty, new Binding(nameof(PanelTile.Tile)));
        face.SetBinding(TileFace.MarkProperty, new Binding(nameof(PanelTile.Mark)));
        host.Content = face;
    }

    public void ShowAssistant()
    {
        Dispatcher.VerifyAccess();
        if (!closed) Surface.SelectedIndex = 0;
    }

    private void TryTile(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: PanelTile tile } &&
            model.TileSelection(tile) is { } trial && model.Commands.SelectTrial is { } command &&
            command.CanExecute(trial)) command.Execute(trial);
    }

    public void Present(DisplaySnapshot snapshot)
    {
        Dispatcher.VerifyAccess();
        if (!closed) model.Present(snapshot);
    }
}
