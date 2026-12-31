using System.Collections.Immutable;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace MahjongCodex.App.Demo;

public partial class DemoWindow : Window
{
    private sealed class Clock : DispatcherTimer, IPlaybackTimer
    {
        public Clock() => Interval = TimeSpan.FromSeconds(2);
    }

    private readonly DemoPlayer player;
    private bool syncing = true;
    private int displayedMatch = -1;

    public event EventHandler? OpenAssistantRequested;

    public DemoWindow(ImmutableArray<DemoMatch> matches)
    {
        InitializeComponent();
        player = new(matches, new Clock());
        Matches.ItemsSource = player.MatchLabels;
        player.Changed += Sync;
        Sync(this, EventArgs.Empty);
    }

    // Replacing ItemsSource and reducing Maximum can emit intermediate selection events.
    private void Sync(object? sender, EventArgs e)
    {
        syncing = true;
        try
        {
            if (displayedMatch != player.MatchIndex)
            {
                Matches.SelectedIndex = displayedMatch = player.MatchIndex;
                Hands.ItemsSource = player.HandLabels;
            }
            Hands.SelectedIndex = player.HandIndex;
            Timeline.Maximum = player.Last;
            Timeline.Value = player.TurnIndex;
            Previous.IsEnabled = player.CanBack;
            Next.IsEnabled = player.CanForward;
            Play.IsEnabled = Timeline.IsEnabled = player.CanPlay;
            Play.Content = player.PlayLabel;
            DataContext = player.Frame;
        }
        finally { syncing = false; }
    }

    private void MatchChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!syncing) player.SelectMatch(Matches.SelectedIndex);
    }

    private void HandChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!syncing) player.SelectHand(Hands.SelectedIndex);
    }

    private void Scrub(object sender, MouseButtonEventArgs e) => player.Pause();

    private void Seek(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!syncing) player.Seek((int)Math.Round(e.NewValue));
    }

    private void Back(object sender, RoutedEventArgs e) => player.Seek(player.TurnIndex - 1);
    private void Forward(object sender, RoutedEventArgs e) => player.Seek(player.TurnIndex + 1);
    private void Toggle(object sender, RoutedEventArgs e) => player.Toggle();

    private void OpenAssistant(object sender, RoutedEventArgs e)
    {
        player.Pause();
        OpenAssistantRequested?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnClosed(EventArgs e)
    {
        player.Changed -= Sync;
        player.Dispose();
        base.OnClosed(e);
    }
}
