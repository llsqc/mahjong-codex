using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MahjongCodex.Desktop.Presentation;
using MahjongCodex.Desktop.Theme;

namespace MahjongCodex.Desktop.History;

public partial class HistoryView : UserControl, IDisplaySink
{
    readonly HistoryViewModel model;
    System.Collections.Immutable.ImmutableArray<HistoryGroup> displayedGroups;
    HistoryGroup? displayedGroup;
    bool refreshing;

    public HistoryView(DisplayCommands commands)
    {
        model = new(commands);
        InitializeComponent();
        Refresh();
    }

    public void Present(DisplaySnapshot snapshot)
    {
        Dispatcher.VerifyAccess();
        model.Present(snapshot);
        Refresh();
    }

    void Refresh()
    {
        refreshing = true;
        try
        {
            // Avoid reboxing the arrays and resetting keyboard focus on each live refresh.
            if (displayedGroups != model.Groups)
            {
                displayedGroups = model.Groups;
                Hands.ItemsSource = displayedGroups;
            }
            Hands.SelectedItem = model.Group;
            Hands.IsEnabled = model.CanSelect;
            Notice.Text = model.Status;
            Notice.Visibility = model.Status.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            Review.Visibility = model.Current == null ? Visibility.Collapsed : Visibility.Visible;
            if (!ReferenceEquals(displayedGroup, model.Group))
            {
                displayedGroup = model.Group;
                Turns.ItemsSource = Picker.ItemsSource = displayedGroup?.Rows;
            }
            var changed = !ReferenceEquals(Turns.SelectedItem, model.Current);
            Turns.SelectedItem = Picker.SelectedItem = model.Current;
            Turns.IsEnabled = Picker.IsEnabled = model.CanSelect;
            if (changed && model.Current != null && Turns.IsVisible) Turns.ScrollIntoView(model.Current);
            Back.IsEnabled = model.CanChoose(model.Neighbor(-1));
            Forward.IsEnabled = model.CanChoose(model.Neighbor(1));
            if (!ReferenceEquals(Details.DataContext, model.Current?.Detail))
            {
                Details.DataContext = model.Current?.Detail;
                Tiles.Children.Clear();
                if (model.Current is { } row)
                    foreach (var tile in row.Detail.Hand)
                        Tiles.Children.Add(new TileFace { Tile = tile, Margin = new Thickness(2) });
                Scroll.ScrollToTop();
            }
        }
        finally { refreshing = false; }
    }

    void OnSelection(object sender, SelectionChangedEventArgs e)
    {
        if (refreshing || e.AddedItems.Count == 0) return;
        model.Choose(e.AddedItems[0] switch
        {
            HistoryGroup group => group.Rows[0],
            HistoryRow row => row,
            _ => null
        });
        Refresh();
    }

    void OnStep(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        var focused = button.IsKeyboardFocused;
        model.Choose(model.Neighbor(button == Back ? -1 : 1));
        Refresh();
        if (focused && !button.IsEnabled) FocusTurns();
    }

    void FocusTurns()
    {
        if (Picker.IsVisible) Picker.Focus();
        else if (Turns.ItemContainerGenerator.ContainerFromItem(model.Current) is ListBoxItem item) item.Focus();
        else Turns.Focus();
    }

    void OnResize(object sender, SizeChangedEventArgs e)
    {
        var narrow = HistoryViewModel.IsNarrow(e.NewSize.Width);
        ListColumn.Width = new GridLength(narrow ? 0 : 240);
        Body.Margin = new Thickness(narrow ? 0 : 16, 0, 0, 0);
        Picker.Visibility = narrow ? Visibility.Visible : Visibility.Collapsed;
        Turns.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        if (!narrow && model.Current != null) Turns.ScrollIntoView(model.Current);
    }

    void OnTurnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Details.IsExpanded = true;
            e.Handled = true;
        }
        else OnDetailKey(sender, e);
    }

    void OnDetailKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || !Details.IsExpanded) return;
        Details.IsExpanded = false;
        FocusTurns();
        e.Handled = true;
    }
}
