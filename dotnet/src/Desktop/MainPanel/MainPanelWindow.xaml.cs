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

    public MainPanelWindow(ViewSlots slots, DisplayCommands commands)
    {
        model = new(slots, commands);
        InitializeComponent();
        DataContext = model;
        Surface.SizeChanged += (_, e) => model.Resize(e.NewSize.Width);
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

    public void Present(DisplaySnapshot snapshot)
    {
        Dispatcher.VerifyAccess();
        if (!closed) model.Present(snapshot);
    }
}
