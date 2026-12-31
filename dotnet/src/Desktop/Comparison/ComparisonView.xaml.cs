using System.Windows.Data;
using MahjongCodex.Desktop.Theme;
using System.Windows;
using System.Windows.Controls;
using MahjongCodex.Desktop.Presentation;

namespace MahjongCodex.Desktop.Comparison;

public partial class ComparisonView : UserControl, IDisplaySink
{
    private readonly DisplayCommands commands;
    private (string Match, string Hand, int Turn, string Mode)? scene;
    private int? seat;

    public ComparisonView(DisplayCommands commands)
    {
        this.commands = commands;
        InitializeComponent();
        Present(new());
    }

    private void BindTile(object sender, EventArgs args)
    {
        var host = (ContentControl)sender;
        var face = new TileFace();
        face.SetBinding(TileFace.TileProperty, new Binding(nameof(Tag)) { Source = host });
        host.Content = face;
    }

    protected override Size MeasureOverride(Size constraint)
    {
        // The host supplies the inner width after the prototype's 3.5% side margins.
        var width = constraint.Width;
        var stacked = width <= 1050 * .93 + 1;
        Grid.SetColumn(RightCard, stacked ? 0 : 2);
        Grid.SetRow(RightCard, stacked ? 1 : 0);
        Gap.Width = new GridLength(stacked ? 0 : 16);
        RightColumn.Width = new GridLength(stacked ? 0 : 118, GridUnitType.Star);
        RightCard.Margin = new Thickness(0, stacked ? 16 : 0, 0, 0);
        LeftCard.Padding = RightCard.Padding = width <= 820 * .93 + 1
            ? new Thickness(15) : new Thickness(21, 19, 21, 19);
        return base.MeasureOverride(constraint);
    }

    private void ChangeSeat(object sender, RoutedEventArgs args)
    {
        seat = sender == Upper ? 0 : sender == Across ? 1 : 2;
        if (DataContext is ComparisonModel model) River.DataContext = model.Seats[seat.Value];
    }

    private void ToggleText(object sender, RoutedEventArgs args)
    {
        if (DataContext is ComparisonModel model) RefreshDetails(model);
    }

    private void RefreshDetails(ComparisonModel model)
    {
        var all = AllRows.IsChecked == true;
        Candidates.ItemsSource = model.Candidates(all);
        AllRows.Content = all ? "收起列表" : $"全部 {model.Rows.Length} 种";
        Sign.Text = Versus.IsChecked == true ? "−" : "＋";
        Evidence.Content = Evidence.IsChecked == true ? "收起 −" : "判断依据 ＋";
        Reason.Content = Reason.IsChecked == true ? "收起牌理 −" : "查看牌理 ＋";
    }

    public void Present(DisplaySnapshot snapshot)
    {
        var next = snapshot.Demo?.Mode == "other" ? null : ComparisonModel.FromPublished(snapshot, commands);
        var demo = snapshot.Demo;
        var previous = DataContext as ComparisonModel;
        var oldScene = scene;
        scene = demo == null ? null : (demo.MatchTitle, demo.HandLabel, demo.TurnNumber, demo.Mode);
        if (next == null || previous?.Key != next.Key || oldScene != scene)
        {
            AllRows.IsChecked = Reason.IsChecked = Evidence.IsChecked = Versus.IsChecked = false;
            seat = null;
        }
        DataContext = next;
        Visibility = next == null ? Visibility.Collapsed : Visibility.Visible;
        if (next == null)
        {
            River.DataContext = null;
            Candidates.ItemsSource = null;
            return;
        }
        var index = seat ?? next.WatchIndex;
        new[] { Upper, Across, Lower }[index].IsChecked = true;
        River.DataContext = next.Seats[index];
        RefreshDetails(next);
    }
}
