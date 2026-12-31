using MahjongCodex.Desktop.Theme;
using System.Windows;
using System.Windows.Controls;
using MahjongCodex.Desktop.Presentation;

namespace MahjongCodex.Desktop.Comparison;

public partial class ComparisonView : UserControl, IDisplaySink
{
    private readonly DisplayCommands commands;

    public ComparisonView(DisplayCommands commands)
    {
        this.commands = commands;
        InitializeComponent();
        Present(new());
    }

    private void OnCandidateChanged(object sender, DependencyPropertyChangedEventArgs args)
    {
        var host = (ContentControl)sender;
        host.Content = args.NewValue is ComparisonRow { Tile: { } tile } row
            ? new TileFace { Tile = tile, Mark = row.Mark, Margin = new Thickness(0, 0, 8, 0) }
            : null;
    }

    public void Present(DisplaySnapshot snapshot)
    {
        var previous = DataContext as ComparisonModel;
        var next = ComparisonModel.FromPublished(snapshot, commands);
        DataContext = next;
        Visibility = next == null ? Visibility.Collapsed : Visibility.Visible;
        Details.IsExpanded = next?.ExpandAfter(previous, Details.IsExpanded) == true;
    }
}
