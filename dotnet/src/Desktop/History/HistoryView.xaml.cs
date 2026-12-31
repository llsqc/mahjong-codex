using System.Globalization;
using MahjongCodex.Desktop.Theme;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using MahjongCodex.Desktop.Presentation;

namespace MahjongCodex.Desktop.History;

public sealed record SelectedReview(HistoryRow Row, string Annotation);

// Only materialize the hand for the selected card, even in a long match.
public sealed class SelectedReviewConverter : IMultiValueConverter
{
    public object? Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values is [HistoryRow row, SelectedReview review] && ReferenceEquals(row, review.Row) ? review : null;

    public object[] ConvertBack(object value, Type[] types, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public partial class HistoryView : UserControl, IDisplaySink
{
    readonly HistoryViewModel model;
    System.Collections.Immutable.ImmutableArray<HistoryGroup> displayedGroups;

    public static readonly DependencyProperty SelectionProperty =
        DependencyProperty.Register(nameof(Selection), typeof(SelectedReview), typeof(HistoryView));

    public SelectedReview? Selection
    {
        get => (SelectedReview?)GetValue(SelectionProperty);
        private set => SetValue(SelectionProperty, value);
    }

    public HistoryView(DisplayCommands commands)
    {
        model = new(commands);
        InitializeComponent();
        Home.Command = model.Home;
        Home.Visibility = model.Home == null ? Visibility.Collapsed : Visibility.Visible;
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
        Title.Text = model.Title;
        Result.Text = model.Result;
        Result.Visibility = model.Result.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        Notice.Text = model.Status;
        Notice.Visibility = model.Status.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (displayedGroups != model.Groups)
        {
            displayedGroups = model.Groups;
            Groups.ItemsSource = displayedGroups;
            Scroll.ScrollToTop();
        }
        if (!ReferenceEquals(Selection?.Row, model.Current) || Selection?.Annotation != model.Annotation)
            Selection = model.Current is { } row ? new(row, model.Annotation) : null;
    }

    void OnCardLoaded(object sender, RoutedEventArgs e)
    {
        var card = (ContentControl)sender;
        if (BindingOperations.IsDataBound(card, ContentControl.ContentProperty)) return;
        card.SetBinding(ContentControl.ContentProperty, new MultiBinding
        {
            Mode = BindingMode.OneWay,
            Converter = new SelectedReviewConverter(),
            Bindings = { new Binding(), new Binding(nameof(Selection)) { Source = this } }
        });
    }

    void OnHandLoaded(object sender, RoutedEventArgs e) => ShowHand((WrapPanel)sender);
    void OnHandChanged(object sender, DependencyPropertyChangedEventArgs e) => ShowHand((WrapPanel)sender);

    static void ShowHand(WrapPanel panel)
    {
        if (ReferenceEquals(panel.Tag, panel.DataContext)) return;
        panel.Tag = panel.DataContext;
        panel.Children.Clear();
        if (panel.DataContext is not SelectedReview review) return;
        var detail = review.Row.Detail;
        int draw = detail.Draw == null ? -1 : detail.Hand.LastIndexOf(detail.Draw);
        var sorted = detail.Hand.Select((tile, index) => (tile, drawn: index == draw))
            .OrderBy(x => x.drawn)
            .ThenBy(x => x.tile == null ? 4 : "mpsz".IndexOf(x.tile.Code[1]))
            .ThenBy(x => x.tile?.Base[0]);
        foreach (var item in sorted)
            panel.Children.Add(new Viewbox
            {
                Width = 34, Height = 50, Margin = new Thickness(item.drawn ? 12 : 0, 0, 3, 3),
                Child = new TileFace { Tile = item.tile }
            });
    }

    void OnTurn(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: HistoryRow row })
        {
            model.Choose(row);
            Refresh();
        }
    }

    void OnDetailVisible(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is FrameworkElement { IsVisible: true } element)
            element.Dispatcher.InvokeAsync(() =>
            {
                if (element.IsVisible && element.Parent is StackPanel turn) turn.BringIntoView();
            }, System.Windows.Threading.DispatcherPriority.Loaded);
    }
}
